
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Infrastructure.Persistence
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using SmallSteps.Application.Abstractions;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Trackers;
    using Microsoft.Data.Sqlite;

    /// <summary>
    /// Provides SQLite persistence for trackers and their field definitions.
    /// </summary>
    public sealed class SqliteTrackerRepository : ITrackerRepository
    {
        private readonly SqliteConnectionFactory _connectionFactory;

        public SqliteTrackerRepository(SqliteConnectionFactory connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);

            _connectionFactory = connectionFactory;
        }

        /// <summary>
        /// Saves a tracker and all its field definitions.
        /// </summary>
        public void Add(Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(tracker);

            using SqliteConnection connection = _connectionFactory.CreateConnection();

            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    INSERT INTO Trackers
                    (
                        Id,
                        Name,
                        IsArchived,
                        Icon,
                        Description
                    )
                    VALUES
                    (
                        $id,
                        $name,
                        $isArchived,
                        $icon,
                        $description
                    );
                    """;

                command.Parameters.AddWithValue("$id", tracker.Id.ToString("D"));
                command.Parameters.AddWithValue("$name", tracker.Name);
                command.Parameters.AddWithValue("$isArchived", tracker.IsArchived ? 1 : 0);
                command.Parameters.AddWithValue("$icon", tracker.Icon);
                command.Parameters.AddWithValue("$description", tracker.Description);

                command.ExecuteNonQuery();
            }

            foreach (FieldDefinition field in tracker.Fields)
            {
                InsertFieldDefinition(connection, transaction, tracker.Id, field);
            }

            transaction.Commit();
        }

        /// <summary>
        /// Updates a tracker and synchronizes its field definitions.
        /// </summary>
        public void Update(Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(tracker);

            using SqliteConnection connection = _connectionFactory.CreateConnection();

            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            // Update the tracker itself.
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    UPDATE Trackers
                    SET
                        Name = $name,
                        IsArchived = $isArchived,
                        Icon = $icon,
                        Description = $description
                    WHERE Id = $id;
                    """;

                command.Parameters.AddWithValue("$id", tracker.Id.ToString("D"));
                command.Parameters.AddWithValue("$name", tracker.Name);
                command.Parameters.AddWithValue("$isArchived", tracker.IsArchived ? 1 : 0);
                command.Parameters.AddWithValue("$icon", tracker.Icon);
                command.Parameters.AddWithValue("$description", tracker.Description);

                int affectedRows = command.ExecuteNonQuery();

                if (affectedRows != 1)
                {
                    throw new KeyNotFoundException("The tracker was not found.");
                }
            }

            // Retrieve the field definitions currently stored in the database.
            HashSet<Guid> existingFieldIds = [];

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    SELECT Id
                    FROM FieldDefinitions
                    WHERE TrackerId = $trackerId;
                    """;

                command.Parameters.AddWithValue("$trackerId", tracker.Id.ToString("D"));

                using SqliteDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    existingFieldIds.Add(ReadGuid(reader.GetString(0), "FieldDefinitions.Id"));
                }
            }

            // Synchronize the fields currently present in the Domain aggregate.
            HashSet<Guid> currentFieldIds = [];

            foreach (FieldDefinition field in tracker.Fields)
            {
                currentFieldIds.Add(field.Id);

                if (existingFieldIds.Contains(field.Id))
                {
                    UpdateFieldDefinition(connection, transaction, tracker.Id, field);
                }
                else
                {
                    InsertFieldDefinition(connection, transaction, tracker.Id, field);
                }
            }

            // Remove field definitions no longer present in the aggregate.
            foreach (Guid existingFieldId in existingFieldIds)
            {
                if (currentFieldIds.Contains(existingFieldId))
                {
                    continue;
                }

                EnsureFieldHasNoHistoricalResponses(connection, transaction, tracker.Id, existingFieldId);

                using SqliteCommand command = connection.CreateCommand();

                command.Transaction = transaction;

                command.CommandText =
                    """
                    DELETE FROM FieldDefinitions
                    WHERE Id = $id
                      AND TrackerId = $trackerId;
                    """;

                command.Parameters.AddWithValue("$id", existingFieldId.ToString("D"));

                command.Parameters.AddWithValue("$trackerId", tracker.Id.ToString("D"));

                if (command.ExecuteNonQuery() != 1)
                {
                    throw new InvalidOperationException("A field definition could not be removed.");
                }
            }

            transaction.Commit();
        }

        /// <summary>
        /// Permanently deletes a tracker and all its fields, entries, and responses.
        /// </summary>
        public bool Remove(Guid trackerId)
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            // Responses reference FieldDefinitions with ON DELETE RESTRICT.
            // Remove responses first, then entries and fields, and finally the tracker.
            ExecuteTrackerDelete(
                connection,
                transaction,
                "DELETE FROM Responses WHERE TrackerId = $trackerId;",
                trackerId);

            ExecuteTrackerDelete(
                connection,
                transaction,
                "DELETE FROM Entries WHERE TrackerId = $trackerId;",
                trackerId);

            ExecuteTrackerDelete(
                connection,
                transaction,
                "DELETE FROM FieldDefinitions WHERE TrackerId = $trackerId;",
                trackerId);

            int affectedRows = ExecuteTrackerDelete(
                connection,
                transaction,
                "DELETE FROM Trackers WHERE Id = $trackerId;",
                trackerId);

            transaction.Commit();
            return affectedRows == 1;
        }

        private static int ExecuteTrackerDelete(
            SqliteConnection connection,
            SqliteTransaction transaction,
            string commandText,
            Guid trackerId)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = commandText;
            command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
            return command.ExecuteNonQuery();
        }

        /// <summary>
        /// Retrieves a tracker and all its field definitions by identifier.
        /// </summary>
        public Tracker? GetById(Guid id)
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();

            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            string name;
            string icon;
            string description;
            bool isArchived;

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    SELECT
                        Name,
                        IsArchived,
                        Icon,
                        Description
                    FROM Trackers
                    WHERE Id = $id;
                    """;

                command.Parameters.AddWithValue("$id", id.ToString("D"));

                using SqliteDataReader reader = command.ExecuteReader();

                if (!reader.Read())
                {
                    return null;
                }

                name = reader.GetString(0);
                isArchived = reader.GetInt64(1) == 1;
                icon = reader.GetString(2);
                description = reader.GetString(3);
            }

            List<FieldDefinition> fields = LoadFieldDefinitions(connection, transaction, id);

            Tracker result = Tracker.Rehydrate(id, name, icon, description, isArchived, fields);

            transaction.Commit();

            return result;
        }

        /// <summary>
        /// Retrieves all trackers and their field definitions.
        /// </summary>
        public IReadOnlyList<Tracker> GetAll()
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();

            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            List<TrackerData> trackers = [];
            Dictionary<Guid, TrackerData> trackersById = [];

            // Retrieve all trackers.
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    SELECT Id, Name, IsArchived, Icon, Description
                    FROM Trackers
                    ORDER BY Name COLLATE NOCASE, Id;
                    """;

                using SqliteDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    Guid id = ReadGuid(reader.GetString(0), "Trackers.Id");

                    TrackerData tracker = new(
                        id,
                        reader.GetString(1),
                        reader.GetInt64(2) == 1,
                        reader.GetString(3),
                        reader.GetString(4));

                    trackers.Add(tracker);
                    trackersById.Add(id, tracker);
                }
            }

            // Retrieve all field definitions and associate them with their trackers.
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    SELECT
                        TrackerId,
                        Id,
                        Name,
                        FieldType,
                        DisplayOrder
                    FROM FieldDefinitions
                    ORDER BY TrackerId, DisplayOrder, Id;
                    """;

                using SqliteDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    Guid trackerId = ReadGuid(reader.GetString(0), "FieldDefinitions.TrackerId");

                    if (!trackersById.TryGetValue(trackerId, out TrackerData? tracker))
                    {
                        throw new InvalidDataException("A field definition references a tracker that does not exist.");
                    }

                    tracker.Fields.Add(ReadFieldDefinition(reader, 1, 2, 3, 4));
                }
            }

            List<Tracker> result = [];

            foreach (TrackerData tracker in trackers)
            {
                result.Add(Tracker.Rehydrate(
                    tracker.Id,
                    tracker.Name,
                    tracker.Icon,
                    tracker.Description,
                    tracker.IsArchived,
                    tracker.Fields));
            }

            transaction.Commit();

            return result;
        }
        private static List<FieldDefinition> LoadFieldDefinitions(
                    SqliteConnection connection,
                    SqliteTransaction transaction,
                    Guid trackerId)
        {
            List<FieldDefinition> fields = [];

            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText =
                """
                SELECT
                    Id,
                    Name,
                    FieldType,
                    DisplayOrder
                FROM FieldDefinitions
                WHERE TrackerId = $trackerId
                ORDER BY DisplayOrder, Id;
                """;

            command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));

            using SqliteDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                fields.Add(ReadFieldDefinition(reader, 0, 1, 2, 3));
            }

            return fields;
        }
        private static FieldDefinition ReadFieldDefinition(SqliteDataReader reader, int idOrdinal, int nameOrdinal, int typeOrdinal, int displayOrderOrdinal)
        {
            Guid id = ReadGuid(reader.GetString(idOrdinal), "FieldDefinitions.Id");

            string name = reader.GetString(nameOrdinal);
            string fieldTypeName = reader.GetString(typeOrdinal);

            if (!Enum.TryParse(fieldTypeName, ignoreCase: false, out FieldType fieldType) ||
                !Enum.IsDefined(typeof(FieldType), fieldType))
            {
                throw new InvalidDataException(
                    $"Unsupported field type '{fieldTypeName}'.");
            }

            int displayOrder = reader.GetInt32(displayOrderOrdinal);

            return FieldDefinition.Rehydrate(id, name, fieldType, displayOrder);
        }

        private static void InsertFieldDefinition(SqliteConnection connection, SqliteTransaction transaction, Guid trackerId, FieldDefinition field)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText =
                """
                INSERT INTO FieldDefinitions
                (
                    Id,
                    TrackerId,
                    Name,
                    FieldType,
                    DisplayOrder
                )
                VALUES
                (
                    $id,
                    $trackerId,
                    $name,
                    $fieldType,
                    $displayOrder
                );
                """;

            command.Parameters.AddWithValue("$id", field.Id.ToString("D"));
            command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
            command.Parameters.AddWithValue("$name", field.Name);
            command.Parameters.AddWithValue("$fieldType", field.Type.ToString());
            command.Parameters.AddWithValue("$displayOrder", field.DisplayOrder);

            command.ExecuteNonQuery();
        }

        private static void UpdateFieldDefinition(SqliteConnection connection, SqliteTransaction transaction, Guid trackerId, FieldDefinition field)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText =
                """
                UPDATE FieldDefinitions
                SET
                    Name = $name,
                    DisplayOrder = $displayOrder
                WHERE Id = $id
                    AND TrackerId = $trackerId
                    AND FieldType = $fieldType;
                """;

            command.Parameters.AddWithValue("$id", field.Id.ToString("D"));
            command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
            command.Parameters.AddWithValue("$name", field.Name);
            command.Parameters.AddWithValue("$displayOrder", field.DisplayOrder);
            command.Parameters.AddWithValue("$fieldType", field.Type.ToString());

            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("A field definition could not be updated because its stored type does not match.");
            }
        }

        private static void EnsureFieldHasNoHistoricalResponses(SqliteConnection connection, SqliteTransaction transaction, Guid trackerId, Guid fieldId)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText =
                """
                SELECT EXISTS
                (
                    SELECT 1
                    FROM Responses
                    WHERE FieldDefinitionId = $fieldId
                        AND TrackerId = $trackerId
                );
                """;

            command.Parameters.AddWithValue("$fieldId", fieldId.ToString("D"));
            command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));

            bool hasHistoricalResponses = Convert.ToInt64(command.ExecuteScalar()) == 1;

            if (hasHistoricalResponses)
            {
                throw new InvalidOperationException("A field definition cannot be removed because it has historical responses.");
            }
        }

        private static Guid ReadGuid(string value, string columnName)
        {
            if (!Guid.TryParseExact(value, "D", out Guid id) || id == Guid.Empty)
            {
                throw new InvalidDataException($"The database contains an invalid identifier in {columnName}.");
            }

            return id;
        }

        private sealed class TrackerData
        {
            public TrackerData(
                Guid id,
                string name,
                bool isArchived,
                string icon,
                string description)
            {
                Id = id;
                Name = name;
                IsArchived = isArchived;
                Icon = icon;
                Description = description;
            }

            public Guid Id { get; }

            public string Name { get; }

            public bool IsArchived { get; }

            public string Icon { get; }

            public string Description { get; }

            public List<FieldDefinition> Fields { get; } = [];
        }
    }
}
