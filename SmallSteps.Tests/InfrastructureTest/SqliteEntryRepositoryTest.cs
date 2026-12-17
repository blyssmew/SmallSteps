// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using Microsoft.Data.Sqlite;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Infrastructure.Persistence;

    public sealed class SqliteEntryRepositoryTest : IDisposable
    {
        private readonly string _directoryPath;
        private readonly SqliteConnectionFactory _connectionFactory;
        private readonly SqliteTrackerRepository _trackerRepository;
        private readonly SqliteEntryRepository _repository;

        public SqliteEntryRepositoryTest()
        {
            _directoryPath = Path.Combine(
                Path.GetTempPath(),
                "SmallSteps.Tests",
                Guid.NewGuid().ToString("N"));

            string databasePath = Path.Combine(_directoryPath, "smallsteps.db");
            _connectionFactory = new SqliteConnectionFactory(databasePath);

            SmallStepsDatabase database = new(_connectionFactory);
            database.Initialize();

            _trackerRepository = new SqliteTrackerRepository(_connectionFactory);
            _repository = new SqliteEntryRepository(_connectionFactory);
        }

        [Fact]
        public void Add_ShouldPersistEntryAndAllTypedResponses()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            FieldDefinition checkboxField = new("Completed", FieldType.Checkbox, 0);
            FieldDefinition durationField = new("Duration", FieldType.Duration, 1);
            FieldDefinition textField = new("Notes", FieldType.Text, 2);
            FieldDefinition unansweredField = new("Mood", FieldType.Checkbox, 3);

            tracker.AddField(checkboxField);
            tracker.AddField(durationField);
            tracker.AddField(textField);
            tracker.AddField(unansweredField);
            _trackerRepository.Add(tracker);

            DateTimeOffset originalDate = new(
                2026, 12, 12, 13, 45, 0, TimeSpan.FromHours(-5));

            Entry entry = new(tracker.Id, originalDate);

            Response checkbox = new(entry, tracker, checkboxField);
            checkbox.SetValue(false);

            Response duration = new(entry, tracker, durationField);
            duration.SetValue(0);

            Response text = new(entry, tracker, textField);
            text.SetValue(string.Empty);

            Response unanswered = new(entry, tracker, unansweredField);

            entry.AddResponse(checkbox);
            entry.AddResponse(duration);
            entry.AddResponse(text);
            entry.AddResponse(unanswered);

            // Act
            _repository.Add(entry);
            Entry result = Assert.Single(_repository.GetByTrackerId(tracker.Id));

            // Assert: entry identity and UTC date.
            Assert.Equal(entry.Id, result.Id);
            Assert.Equal(tracker.Id, result.TrackerId);
            Assert.Equal(originalDate.ToUniversalTime(), result.Date);

            // Assert: response identities and values are preserved.
            Assert.Equal(4, result.Responses.Count);

            Response restoredCheckbox = Assert.Single(result.Responses, response => response.FieldDefinitionId == checkboxField.Id);
            Assert.Equal(checkbox.Id, restoredCheckbox.Id);
            Assert.True(restoredCheckbox.TryGetValue(out object? checkboxValue));
            Assert.Equal(false, checkboxValue);

            Response restoredDuration = Assert.Single(result.Responses, response => response.FieldDefinitionId == durationField.Id);
            Assert.Equal(duration.Id, restoredDuration.Id);
            Assert.True(restoredDuration.TryGetValue(out object? durationValue));
            Assert.Equal(0, durationValue);

            Response restoredText = Assert.Single(result.Responses, response => response.FieldDefinitionId == textField.Id);
            Assert.Equal(text.Id, restoredText.Id);
            Assert.True(restoredText.TryGetValue(out object? textValue));
            Assert.Equal(string.Empty, textValue);

            Response restoredUnanswered = Assert.Single(result.Responses, response => response.FieldDefinitionId == unansweredField.Id);
            Assert.Equal(unanswered.Id, restoredUnanswered.Id);
            Assert.False(restoredUnanswered.HasValue);
            Assert.False(restoredUnanswered.TryGetValue(out _));
        }

        [Fact]
        public void Add_ShouldSupportEntryWithoutResponses()
        {
            // Arrange
            Tracker tracker = new("Tracker without fields");
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);

            // Act
            _repository.Add(entry);

            // Assert
            Entry result = Assert.Single(_repository.GetByTrackerId(tracker.Id));
            Assert.Equal(entry.Id, result.Id);
            Assert.Empty(result.Responses);
        }

        [Fact]
        public void Add_ShouldRollbackEntryWhenResponseViolatesTrackerRelationship()
        {
            // Arrange
            Tracker ownerTracker = new("Owner tracker");
            _trackerRepository.Add(ownerTracker);

            Tracker otherTracker = new("Other tracker");
            FieldDefinition otherField = new("Other field", FieldType.Text, 0);
            otherTracker.AddField(otherField);
            _trackerRepository.Add(otherTracker);

            Entry entry = new(ownerTracker.Id, DateTimeOffset.UtcNow);

            // Create a response whose EntryId matches but whose field belongs to another tracker.
            // The database's composite foreign key must reject this and roll back the entry insert.
            Entry otherTrackersEntryWithSameId = Entry.Rehydrate(
                entry.Id,
                otherTracker.Id,
                entry.Date);

            Response invalidResponse = new(
                otherTrackersEntryWithSameId,
                otherTracker,
                otherField);

            entry.AddResponse(invalidResponse);

            // Act & Assert
            Assert.Throws<SqliteException>(() => _repository.Add(entry));
            Assert.Empty(_repository.GetByTrackerId(ownerTracker.Id));
        }

        [Fact]
        public void Update_ShouldPersistDateAndResponseChangesWithoutChangingIdentifiers()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            FieldDefinition checkboxField = new("Completed", FieldType.Checkbox, 0);
            FieldDefinition textField = new("Notes", FieldType.Text, 1);
            tracker.AddField(checkboxField);
            tracker.AddField(textField);
            _trackerRepository.Add(tracker);

            Entry entry = new(
                tracker.Id,
                new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

            Response checkbox = new(entry, tracker, checkboxField);
            checkbox.SetValue(true);

            Response text = new(entry, tracker, textField);
            text.SetValue("Before update");

            entry.AddResponse(checkbox);
            entry.AddResponse(text);
            _repository.Add(entry);

            DateTimeOffset updatedDate = new(
                2026, 12, 11, 8, 30, 0, TimeSpan.FromHours(-5));

            entry.ChangeDate(updatedDate);
            checkbox.SetValue(false);
            text.Clear();

            // Act
            _repository.Update(entry);

            // Assert
            Entry result = Assert.Single(_repository.GetByTrackerId(tracker.Id));
            Assert.Equal(entry.Id, result.Id);
            Assert.Equal(updatedDate.ToUniversalTime(), result.Date);

            Response restoredCheckbox = Assert.Single(result.Responses, response => response.FieldDefinitionId == checkboxField.Id);
            Assert.Equal(checkbox.Id, restoredCheckbox.Id);
            Assert.True(restoredCheckbox.TryGetValue(out object? checkboxValue));
            Assert.Equal(false, checkboxValue);

            Response restoredText = Assert.Single(result.Responses, response => response.FieldDefinitionId == textField.Id);
            Assert.Equal(text.Id, restoredText.Id);
            Assert.False(restoredText.HasValue);
        }

        [Fact]
        public void Update_ShouldThrowWhenEntryDoesNotExist()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            _trackerRepository.Add(tracker);
            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);

            // Act & Assert
            Assert.Throws<KeyNotFoundException>(() => _repository.Update(entry));
        }

        [Fact]
        public void Remove_ShouldDeleteEntryAndCascadeItsResponses()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            FieldDefinition field = new("Completed", FieldType.Checkbox, 0);
            tracker.AddField(field);
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            entry.AddResponse(new Response(entry, tracker, field));
            _repository.Add(entry);

            // Act
            bool removed = _repository.Remove(entry.Id);
            bool removedAgain = _repository.Remove(entry.Id);

            // Assert
            Assert.True(removed);
            Assert.False(removedAgain);
            Assert.Empty(_repository.GetByTrackerId(tracker.Id));
            Assert.Equal(0L, ExecuteScalar(
                "SELECT COUNT(*) FROM Responses WHERE EntryId = $entryId;",
                ("$entryId", entry.Id.ToString("D"))));
        }

        [Fact]
        public void GetByTrackerId_ShouldReturnOnlyThatTrackersEntriesNewestFirst()
        {
            // Arrange
            Tracker firstTracker = new("First tracker");
            Tracker secondTracker = new("Second tracker");
            _trackerRepository.Add(firstTracker);
            _trackerRepository.Add(secondTracker);

            Entry older = new(
                firstTracker.Id,
                new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
            Entry newer = new(
                firstTracker.Id,
                new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));
            Entry other = new(
                secondTracker.Id,
                new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));

            _repository.Add(older);
            _repository.Add(other);
            _repository.Add(newer);

            // Act
            IReadOnlyList<Entry> result = _repository.GetByTrackerId(firstTracker.Id);

            // Assert
            Assert.Equal(2, result.Count);
            Assert.Equal(newer.Id, result[0].Id);
            Assert.Equal(older.Id, result[1].Id);
        }

        [Fact]
        public void GetByTrackerId_ShouldReturnEmptyListForUnknownTracker()
        {
            IReadOnlyList<Entry> result = _repository.GetByTrackerId(Guid.NewGuid());
            Assert.Empty(result);
        }

        [Fact]
        public void Update_ShouldRejectStoredResponseCollectionMismatch()
        {
            Tracker tracker = new("Mismatch");
            FieldDefinition field = new("Notes", FieldType.Text, 0);
            tracker.AddField(field);
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            Response response = new(entry, tracker, field);
            response.SetValue("Stored");
            entry.AddResponse(response);
            _repository.Add(entry);

            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();
            using (SqliteCommand ignoreChecks = connection.CreateCommand())
            {
                ignoreChecks.CommandText = "PRAGMA ignore_check_constraints = ON;";
                ignoreChecks.ExecuteNonQuery();
            }
            using SqliteCommand delete = connection.CreateCommand();
            delete.CommandText = "DELETE FROM Responses WHERE EntryId = $entryId;";
            delete.Parameters.AddWithValue("$entryId", entry.Id.ToString("D"));
            Assert.Equal(1, delete.ExecuteNonQuery());

            Assert.Throws<InvalidOperationException>(() => _repository.Update(entry));
        }

        [Fact]
        public void GetByTrackerId_ShouldRejectCorruptDatabaseIdentifiersAndFieldTypes()
        {
            Tracker tracker = new("Corrupt");
            FieldDefinition textField = new("Notes", FieldType.Text, 0);
            tracker.AddField(textField);
            _trackerRepository.Add(tracker);
            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            _repository.Add(entry);

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand updateEntry = connection.CreateCommand();
                updateEntry.CommandText = "UPDATE Entries SET Id = 'not-a-guid' WHERE Id = $id;";
                updateEntry.Parameters.AddWithValue("$id", entry.Id.ToString("D"));
                updateEntry.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));
        }

        [Fact]
        public void GetByTrackerId_ShouldRejectResponsesForUnknownFieldsAndMismatchedTypes()
        {
            Tracker tracker = new("Response relationships");
            FieldDefinition field = new("Notes", FieldType.Text, 0);
            tracker.AddField(field);
            _trackerRepository.Add(tracker);

            Tracker otherTracker = new("Other tracker");
            FieldDefinition otherField = new("Completed", FieldType.Checkbox, 0);
            otherTracker.AddField(otherField);
            _trackerRepository.Add(otherTracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            Response response = new(entry, tracker, field);
            response.SetValue("answer");
            entry.AddResponse(response);
            _repository.Add(entry);

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand disableConstraints = connection.CreateCommand();
                disableConstraints.CommandText = "PRAGMA foreign_keys = OFF; PRAGMA ignore_check_constraints = ON;";
                disableConstraints.ExecuteNonQuery();

                using SqliteCommand updateField = connection.CreateCommand();
                updateField.CommandText = "UPDATE Responses SET FieldDefinitionId = $fieldId WHERE Id = $responseId;";
                updateField.Parameters.AddWithValue("$fieldId", otherField.Id.ToString("D"));
                updateField.Parameters.AddWithValue("$responseId", response.Id.ToString("D"));
                updateField.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand restoreFieldAndCorruptType = connection.CreateCommand();
                restoreFieldAndCorruptType.CommandText =
                    """
                    PRAGMA foreign_keys = OFF;
                    PRAGMA ignore_check_constraints = ON;
                    UPDATE Responses
                    SET FieldDefinitionId = $fieldId, FieldType = 'Checkbox'
                    WHERE Id = $responseId;
                    """;
                restoreFieldAndCorruptType.Parameters.AddWithValue("$fieldId", field.Id.ToString("D"));
                restoreFieldAndCorruptType.Parameters.AddWithValue("$responseId", response.Id.ToString("D"));
                restoreFieldAndCorruptType.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));
        }

        [Fact]
        public void Update_ShouldRejectResponseRowsThatCannotBeUpdated()
        {
            Tracker tracker = new("Update response");
            FieldDefinition field = new("Notes", FieldType.Text, 0);
            tracker.AddField(field);
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            Response response = new(entry, tracker, field);
            response.SetValue("before");
            entry.AddResponse(response);
            _repository.Add(entry);

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand ignoreUpdates = connection.CreateCommand();
                ignoreUpdates.CommandText =
                    """
                    CREATE TRIGGER IgnoreResponseUpdates
                    BEFORE UPDATE ON Responses
                    BEGIN
                        SELECT RAISE(IGNORE);
                    END;
                    """;
                ignoreUpdates.ExecuteNonQuery();
            }

            Assert.Throws<InvalidOperationException>(() => _repository.Update(entry));
        }

        [Fact]
        public void GetByTrackerId_ShouldRejectCorruptResponseValues()
        {
            Tracker tracker = new("Corrupt responses");
            FieldDefinition checkbox = new("Completed", FieldType.Checkbox, 0);
            FieldDefinition duration = new("Minutes", FieldType.Duration, 1);
            FieldDefinition text = new("Notes", FieldType.Text, 2);
            tracker.AddField(checkbox);
            tracker.AddField(duration);
            tracker.AddField(text);
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            _repository.Add(entry);

            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();
            using (SqliteCommand ignoreChecks = connection.CreateCommand())
            {
                ignoreChecks.CommandText = "PRAGMA ignore_check_constraints = ON;";
                ignoreChecks.ExecuteNonQuery();
            }

            static Guid InsertResponse(
                SqliteConnection connection,
                Entry entry,
                Tracker tracker,
                FieldDefinition field)
            {
                Guid responseId = Guid.NewGuid();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText =
                    """
                    INSERT INTO Responses
                    (Id, EntryId, TrackerId, FieldDefinitionId, FieldType, ValueBoolean, ValueInteger, ValueText)
                    VALUES ($id, $entryId, $trackerId, $fieldId, $fieldType, $boolean, $integer, $text);
                    """;
                command.Parameters.AddWithValue("$id", responseId.ToString("D"));
                command.Parameters.AddWithValue("$entryId", entry.Id.ToString("D"));
                command.Parameters.AddWithValue("$trackerId", tracker.Id.ToString("D"));
                command.Parameters.AddWithValue("$fieldId", field.Id.ToString("D"));
                command.Parameters.AddWithValue("$fieldType", field.Type.ToString());
                command.Parameters.AddWithValue("$boolean", DBNull.Value);
                command.Parameters.AddWithValue("$integer", DBNull.Value);
                command.Parameters.AddWithValue("$text", DBNull.Value);
                command.ExecuteNonQuery();
                return responseId;
            }

            Guid checkboxResponseId = InsertResponse(connection, entry, tracker, checkbox);
            using (SqliteCommand update = connection.CreateCommand())
            {
                update.CommandText =
                    "UPDATE Responses SET ValueBoolean = 2 WHERE Id = $id;";
                update.Parameters.AddWithValue("$id", checkboxResponseId.ToString("D"));
                update.ExecuteNonQuery();
            }
            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));

            using (SqliteCommand update = connection.CreateCommand())
            {
                update.CommandText =
                    "DELETE FROM Responses; UPDATE Responses SET ValueBoolean = NULL WHERE 0;";
                update.ExecuteNonQuery();
            }

            Guid durationResponseId = InsertResponse(connection, entry, tracker, duration);
            using (SqliteCommand update = connection.CreateCommand())
            {
                update.CommandText =
                    "UPDATE Responses SET ValueInteger = 2147483648 WHERE Id = $id;";
                update.Parameters.AddWithValue("$id", durationResponseId.ToString("D"));
                update.ExecuteNonQuery();
            }
            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));

            using (SqliteCommand update = connection.CreateCommand())
            {
                update.CommandText =
                    "UPDATE Responses SET ValueInteger = -1 WHERE Id = $id;";
                update.Parameters.AddWithValue("$id", durationResponseId.ToString("D"));
                update.ExecuteNonQuery();
            }
            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));

            using (SqliteCommand clear = connection.CreateCommand())
            {
                clear.CommandText = "DELETE FROM Responses;";
                clear.ExecuteNonQuery();
            }

            Guid textResponseId = InsertResponse(connection, entry, tracker, text);
            using (SqliteCommand update = connection.CreateCommand())
            {
                update.CommandText =
                    """
                    UPDATE Responses
                    SET ValueText = 'text',
                        ValueBoolean = 1
                    WHERE Id = $id;
                    """;
                update.Parameters.AddWithValue("$id", textResponseId.ToString("D"));
                update.ExecuteNonQuery();
            }
            Assert.Throws<InvalidDataException>(() => _repository.GetByTrackerId(tracker.Id));
        }

        [Fact]
        public void PrivateReadAndRelationshipGuards_ShouldValidateCorruptValues()
        {
            Tracker tracker = new("Guards");
            FieldDefinition field = new("Notes", FieldType.Text, 0);
            tracker.AddField(field);

            Entry first = new(tracker.Id, DateTimeOffset.UtcNow);
            Entry second = new(tracker.Id, DateTimeOffset.UtcNow);
            Response response = new(first, tracker, field);

            MethodInfo ensure = typeof(SqliteEntryRepository).GetMethod(
                "EnsureResponseBelongsToEntry",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            TargetInvocationException relationshipError =
                Assert.Throws<TargetInvocationException>(
                    () => ensure.Invoke(null, [second, response]));
            Assert.IsType<InvalidOperationException>(relationshipError.InnerException);

            MethodInfo readGuid = typeof(SqliteEntryRepository).GetMethod(
                "ReadGuid",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert.Throws<TargetInvocationException>(
                () => readGuid.Invoke(null, ["not-a-guid", "Responses.Id"]));

            MethodInfo readDate = typeof(SqliteEntryRepository).GetMethod(
                "ReadDateUtc",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert.Throws<TargetInvocationException>(
                () => readDate.Invoke(null, ["not-a-date"]));

            MethodInfo readFieldType = typeof(SqliteEntryRepository).GetMethod(
                "ReadFieldType",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert.Throws<TargetInvocationException>(
                () => readFieldType.Invoke(null, ["Unknown"]));

            Guid validGuid = (Guid)readGuid.Invoke(null, [Guid.NewGuid().ToString("D"), "Responses.Id"])!;
            Assert.NotEqual(Guid.Empty, validGuid);

            DateTimeOffset validDate = (DateTimeOffset)readDate.Invoke(
                null,
                [DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)])!;
            Assert.Equal(DateTimeOffset.UtcNow.Year, validDate.Year);

            Assert.Equal(FieldType.Text, readFieldType.Invoke(null, ["Text"]));

            MethodInfo updateResponse = typeof(SqliteEntryRepository).GetMethod(
                "UpdateResponse",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert.NotNull(updateResponse);
        }

        private long ExecuteScalar(string sql, (string Name, object Value) parameter)
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue(parameter.Name, parameter.Value);

            return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();

            if (Directory.Exists(_directoryPath))
            {
                Directory.Delete(_directoryPath, recursive: true);
            }
        }
    }
}