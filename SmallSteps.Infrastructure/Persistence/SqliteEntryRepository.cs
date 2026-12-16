// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Infrastructure.Persistence
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using Microsoft.Data.Sqlite;
    using SmallSteps.Application.Abstractions;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;

    /// <summary>
    /// Provides SQLite persistence for entries and their field responses.
    /// </summary>
    public sealed class SqliteEntryRepository : IEntryRepository
    {
        private readonly SqliteConnectionFactory _connectionFactory;

        public SqliteEntryRepository(SqliteConnectionFactory connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);
            _connectionFactory = connectionFactory;
        }

        /// <summary>
        /// Saves an entry and all its responses atomically.
        /// </summary>
        public void Add(Entry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);

            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    """
                    INSERT INTO Entries (Id, TrackerId, DateUtc)
                    VALUES ($id, $trackerId, $dateUtc);
                    """;

                command.Parameters.AddWithValue("$id", entry.Id.ToString("D"));
                command.Parameters.AddWithValue("$trackerId", entry.TrackerId.ToString("D"));
                command.Parameters.AddWithValue(
                    "$dateUtc",
                    entry.Date.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));

                command.ExecuteNonQuery();
            }

            foreach (Response response in entry.Responses)
            {
                InsertResponse(connection, transaction, entry, response);
            }

            transaction.Commit();
        }

        /// <summary>
        /// Updates an entry and its existing responses while preserving their identifiers.
        /// </summary>
        public void Update(Entry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);

            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    """
                    UPDATE Entries
                    SET DateUtc = $dateUtc
                    WHERE Id = $id
                      AND TrackerId = $trackerId;
                    """;

                command.Parameters.AddWithValue("$id", entry.Id.ToString("D"));
                command.Parameters.AddWithValue("$trackerId", entry.TrackerId.ToString("D"));
                command.Parameters.AddWithValue(
                    "$dateUtc",
                    entry.Date.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));

                if (command.ExecuteNonQuery() != 1)
                {
                    throw new KeyNotFoundException("The entry was not found.");
                }
            }

            // The Domain keeps the response collection stable after an entry is created.
            // Detect database/domain divergence instead of silently leaving stale responses.
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    """
                    SELECT COUNT(*)
                    FROM Responses
                    WHERE EntryId = $entryId
                      AND TrackerId = $trackerId;
                    """;

                command.Parameters.AddWithValue("$entryId", entry.Id.ToString("D"));
                command.Parameters.AddWithValue("$trackerId", entry.TrackerId.ToString("D"));

                long storedResponseCount = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);

                if (storedResponseCount != entry.Responses.Count)
                {
                    throw new InvalidOperationException(
                        "The stored responses do not match the entry's response collection.");
                }
            }

            foreach (Response response in entry.Responses)
            {
                UpdateResponse(connection, transaction, entry, response);
            }

            transaction.Commit();
        }

        /// <summary>
        /// Deletes an entry. Its responses are deleted by the database cascade.
        /// </summary>
        public bool Remove(Guid entryId)
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Entries WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", entryId.ToString("D"));

            return command.ExecuteNonQuery() == 1;
        }

        /// <summary>
        /// Retrieves all entries for a tracker, including their responses.
        /// Results are ordered newest first, with identifiers as stable tie-breakers.
        /// </summary>
        public IReadOnlyList<Entry> GetByTrackerId(Guid trackerId)
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            Tracker? tracker = LoadTracker(connection, transaction, trackerId);

            if (tracker is null)
            {
                transaction.Commit();
                return Array.Empty<Entry>();
            }

            Dictionary<Guid, FieldDefinition> fieldsById =
                tracker.Fields.ToDictionary(field => field.Id);

            List<Entry> entries = [];
            Dictionary<Guid, Entry> entriesById = [];

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    """
                    SELECT
                        e.Id,
                        e.DateUtc,
                        r.Id,
                        r.FieldDefinitionId,
                        r.FieldType,
                        r.ValueBoolean,
                        r.ValueInteger,
                        r.ValueText
                    FROM Entries AS e
                    LEFT JOIN Responses AS r
                        ON r.EntryId = e.Id
                       AND r.TrackerId = e.TrackerId
                    WHERE e.TrackerId = $trackerId
                    ORDER BY e.DateUtc DESC, e.Id, r.FieldDefinitionId;
                    """;

                command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));

                using SqliteDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    Guid entryId = ReadGuid(reader.GetString(0), "Entries.Id");

                    if (!entriesById.TryGetValue(entryId, out Entry? entry))
                    {
                        DateTimeOffset date = ReadDateUtc(reader.GetString(1));
                        entry = Entry.Rehydrate(entryId, trackerId, date);
                        entriesById.Add(entryId, entry);
                        entries.Add(entry);
                    }

                    // LEFT JOIN keeps entries that legitimately have no responses.
                    if (reader.IsDBNull(2))
                    {
                        continue;
                    }

                    Guid responseId = ReadGuid(reader.GetString(2), "Responses.Id");
                    Guid fieldId = ReadGuid(reader.GetString(3), "Responses.FieldDefinitionId");
                    FieldType responseType = ReadFieldType(reader.GetString(4));

                    if (!fieldsById.TryGetValue(fieldId, out FieldDefinition? field))
                    {
                        throw new InvalidDataException(
                            "A response references a field that does not belong to its tracker.");
                    }

                    if (field.Type != responseType)
                    {
                        throw new InvalidDataException(
                            "A response field type does not match its field definition.");
                    }

                    object? value = ReadResponseValue(reader, responseType, 5, 6, 7);
                    Response response = Response.Rehydrate(
                        responseId,
                        entry,
                        tracker,
                        field,
                        value);

                    entry.AddResponse(response);
                }
            }

            transaction.Commit();
            return entries.AsReadOnly();
        }

        private static Tracker? LoadTracker(
            SqliteConnection connection,
            SqliteTransaction transaction,
            Guid trackerId)
        {
            string name;
            bool isArchived;

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    """
                    SELECT Name, IsArchived
                    FROM Trackers
                    WHERE Id = $id;
                    """;
                command.Parameters.AddWithValue("$id", trackerId.ToString("D"));

                using SqliteDataReader reader = command.ExecuteReader();

                if (!reader.Read())
                {
                    return null;
                }

                name = reader.GetString(0);
                isArchived = reader.GetInt64(1) == 1;
            }

            List<FieldDefinition> fields = [];

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    """
                    SELECT Id, Name, FieldType, DisplayOrder
                    FROM FieldDefinitions
                    WHERE TrackerId = $trackerId
                    ORDER BY DisplayOrder, Id;
                    """;
                command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));

                using SqliteDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    Guid fieldId = ReadGuid(reader.GetString(0), "FieldDefinitions.Id");
                    string fieldName = reader.GetString(1);
                    FieldType fieldType = ReadFieldType(reader.GetString(2));
                    int displayOrder = reader.GetInt32(3);

                    fields.Add(FieldDefinition.Rehydrate(
                        fieldId,
                        fieldName,
                        fieldType,
                        displayOrder));
                }
            }

            return Tracker.Rehydrate(trackerId, name, isArchived, fields);
        }

        private static void InsertResponse(
            SqliteConnection connection,
            SqliteTransaction transaction,
            Entry entry,
            Response response)
        {
            EnsureResponseBelongsToEntry(entry, response);
            (object valueBoolean, object valueInteger, object valueText) = GetStoredValues(response);

            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                """
                INSERT INTO Responses
                (
                    Id,
                    EntryId,
                    TrackerId,
                    FieldDefinitionId,
                    FieldType,
                    ValueBoolean,
                    ValueInteger,
                    ValueText
                )
                VALUES
                (
                    $id,
                    $entryId,
                    $trackerId,
                    $fieldDefinitionId,
                    $fieldType,
                    $valueBoolean,
                    $valueInteger,
                    $valueText
                );
                """;

            command.Parameters.AddWithValue("$id", response.Id.ToString("D"));
            command.Parameters.AddWithValue("$entryId", entry.Id.ToString("D"));
            command.Parameters.AddWithValue("$trackerId", entry.TrackerId.ToString("D"));
            command.Parameters.AddWithValue("$fieldDefinitionId", response.FieldDefinitionId.ToString("D"));
            command.Parameters.AddWithValue("$fieldType", response.Type.ToString());
            command.Parameters.AddWithValue("$valueBoolean", valueBoolean);
            command.Parameters.AddWithValue("$valueInteger", valueInteger);
            command.Parameters.AddWithValue("$valueText", valueText);

            command.ExecuteNonQuery();
        }

        private static void UpdateResponse(
            SqliteConnection connection,
            SqliteTransaction transaction,
            Entry entry,
            Response response)
        {
            EnsureResponseBelongsToEntry(entry, response);
            (object valueBoolean, object valueInteger, object valueText) = GetStoredValues(response);

            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                """
                UPDATE Responses
                SET
                    ValueBoolean = $valueBoolean,
                    ValueInteger = $valueInteger,
                    ValueText = $valueText
                WHERE Id = $id
                  AND EntryId = $entryId
                  AND TrackerId = $trackerId
                  AND FieldDefinitionId = $fieldDefinitionId
                  AND FieldType = $fieldType;
                """;

            command.Parameters.AddWithValue("$id", response.Id.ToString("D"));
            command.Parameters.AddWithValue("$entryId", entry.Id.ToString("D"));
            command.Parameters.AddWithValue("$trackerId", entry.TrackerId.ToString("D"));
            command.Parameters.AddWithValue("$fieldDefinitionId", response.FieldDefinitionId.ToString("D"));
            command.Parameters.AddWithValue("$fieldType", response.Type.ToString());
            command.Parameters.AddWithValue("$valueBoolean", valueBoolean);
            command.Parameters.AddWithValue("$valueInteger", valueInteger);
            command.Parameters.AddWithValue("$valueText", valueText);

            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException(
                    "A response could not be updated because its stored identity or field type does not match.");
            }
        }

        private static void EnsureResponseBelongsToEntry(Entry entry, Response response)
        {
            if (response.EntryId != entry.Id)
            {
                throw new InvalidOperationException(
                    "A response does not belong to the entry being persisted.");
            }
        }

        private static (object ValueBoolean, object ValueInteger, object ValueText)
            GetStoredValues(Response response)
        {
            object valueBoolean = DBNull.Value;
            object valueInteger = DBNull.Value;
            object valueText = DBNull.Value;

            if (!response.TryGetValue(out object? value))
            {
                return (valueBoolean, valueInteger, valueText);
            }

            switch (response.Type)
            {
                case FieldType.Checkbox when value is bool checkbox:
                    valueBoolean = checkbox ? 1 : 0;
                    break;

                case FieldType.Duration when value is int duration:
                    valueInteger = duration;
                    break;

                case FieldType.Text when value is string text:
                    valueText = text;
                    break;

                default:
                    throw new InvalidOperationException(
                        "The response value does not match its field type.");
            }

            return (valueBoolean, valueInteger, valueText);
        }

        private static object? ReadResponseValue(
            SqliteDataReader reader,
            FieldType fieldType,
            int booleanOrdinal,
            int integerOrdinal,
            int textOrdinal)
        {
            bool hasBoolean = !reader.IsDBNull(booleanOrdinal);
            bool hasInteger = !reader.IsDBNull(integerOrdinal);
            bool hasText = !reader.IsDBNull(textOrdinal);

            if (!hasBoolean && !hasInteger && !hasText)
            {
                return null;
            }

            switch (fieldType)
            {
                case FieldType.Checkbox when hasBoolean && !hasInteger && !hasText:
                    long booleanValue = reader.GetInt64(booleanOrdinal);

                    if (booleanValue is not 0 and not 1)
                    {
                        throw new InvalidDataException("A checkbox response contains an invalid boolean value.");
                    }

                    return booleanValue == 1;

                case FieldType.Duration when !hasBoolean && hasInteger && !hasText:
                    long durationValue = reader.GetInt64(integerOrdinal);

                    if (durationValue < 0 || durationValue > int.MaxValue)
                    {
                        throw new InvalidDataException("A duration response contains an invalid value.");
                    }

                    return (int)durationValue;

                case FieldType.Text when !hasBoolean && !hasInteger && hasText:
                    return reader.GetString(textOrdinal);

                default:
                    throw new InvalidDataException(
                        "A response contains value columns that do not match its field type.");
            }
        }

        private static FieldType ReadFieldType(string value)
        {
            if (!Enum.TryParse(value, ignoreCase: false, out FieldType fieldType) ||
                !Enum.IsDefined(typeof(FieldType), fieldType))
            {
                throw new InvalidDataException($"The database contains an unsupported field type: {value}.");
            }

            return fieldType;
        }

        private static Guid ReadGuid(string value, string columnName)
        {
            if (!Guid.TryParseExact(value, "D", out Guid id) || id == Guid.Empty)
            {
                throw new InvalidDataException($"The database contains an invalid identifier in {columnName}.");
            }

            return id;
        }

        private static DateTimeOffset ReadDateUtc(string value)
        {
            if (!DateTimeOffset.TryParseExact(
                    value,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTimeOffset date))
            {
                throw new InvalidDataException("The database contains an invalid entry date.");
            }

            return date.ToUniversalTime();
        }
    }
}
