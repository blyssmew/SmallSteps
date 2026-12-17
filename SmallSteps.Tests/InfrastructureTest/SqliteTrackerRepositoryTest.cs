// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using Microsoft.Data.Sqlite;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Infrastructure.Persistence;

    public sealed class SqliteTrackerRepositoryTest : IDisposable
    {
        private readonly string _directoryPath;
        private readonly SqliteConnectionFactory _connectionFactory;
        private readonly SmallStepsDatabase _database;
        private readonly SqliteTrackerRepository _repository;

        public SqliteTrackerRepositoryTest()
        {
            _directoryPath = Path.Combine(
                Path.GetTempPath(),
                "SmallSteps.Tests",
                Guid.NewGuid().ToString("N"));

            string databasePath = Path.Combine(
                _directoryPath,
                "smallsteps.db");

            _connectionFactory = new SqliteConnectionFactory(databasePath);
            _database = new SmallStepsDatabase(_connectionFactory);

            _database.Initialize();

            _repository = new SqliteTrackerRepository(_connectionFactory);
        }

        [Fact]
        public void Add_ShouldPersistTrackerAndItsFields()
        {
            // Arrange
            Tracker tracker = new("Daily habits", "🗣️", "Practice and reflection.");

            FieldDefinition notes = new("Notes", FieldType.Text, 2);
            FieldDefinition checkbox = new("Completed", FieldType.Checkbox, 0);
            FieldDefinition duration = new("Duration", FieldType.Duration, 1);

            tracker.AddField(notes);
            tracker.AddField(checkbox);
            tracker.AddField(duration);

            tracker.Archive();

            // Act
            _repository.Add(tracker);

            Tracker? result = _repository.GetById(tracker.Id);

            // Assert
            Assert.NotNull(result);

            Assert.Equal(tracker.Id, result.Id);
            Assert.Equal("Daily habits", result.Name);
            Assert.Equal("🗣️", result.Icon);
            Assert.Equal("Practice and reflection.", result.Description);
            Assert.True(result.IsArchived);

            Assert.Equal(3, result.Fields.Count);

            Assert.Equal(
                new[] { checkbox.Id, duration.Id, notes.Id },
                result.Fields.Select(field => field.Id));

            Assert.Equal(FieldType.Checkbox, result.Fields[0].Type);
            Assert.Equal(FieldType.Duration, result.Fields[1].Type);
            Assert.Equal(FieldType.Text, result.Fields[2].Type);
        }

        [Fact]
        public void Add_ShouldSupportTrackerWithoutFields()
        {
            // Arrange
            Tracker tracker = new("Empty tracker");

            // Act
            _repository.Add(tracker);

            Tracker? result = _repository.GetById(tracker.Id);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(tracker.Id, result.Id);
            Assert.Empty(result.Fields);
        }

        [Fact]
        public void Add_ShouldRollbackTrackerWhenFieldInsertionFails()
        {
            // Arrange
            Tracker existingTracker = new("Existing tracker");

            FieldDefinition sharedField = new(
                "Notes",
                FieldType.Text,
                0);

            existingTracker.AddField(sharedField);

            _repository.Add(existingTracker);

            Tracker duplicateTracker = new("Duplicate tracker");

            // This field ID already exists in the database.
            duplicateTracker.AddField(sharedField);

            // Act
            Assert.Throws<SqliteException>(
                () => _repository.Add(duplicateTracker));

            // Assert
            Assert.Null(_repository.GetById(duplicateTracker.Id));
            Assert.Single(_repository.GetAll());
        }

        [Fact]
        public void GetById_ShouldReturnNullWhenTrackerDoesNotExist()
        {
            // Act
            Tracker? result = _repository.GetById(Guid.NewGuid());

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public void GetAll_ShouldReturnAllTrackersWithTheirFields()
        {
            // Arrange
            Tracker firstTracker = new("Daily habits");

            firstTracker.AddField(
                new FieldDefinition("Completed", FieldType.Checkbox, 0));

            Tracker secondTracker = new("Vocalisation");

            secondTracker.AddField(
                new FieldDefinition("Duration", FieldType.Duration, 0));

            secondTracker.AddField(
                new FieldDefinition("Notes", FieldType.Text, 1));

            secondTracker.Archive();

            _repository.Add(firstTracker);
            _repository.Add(secondTracker);

            // Act
            var result = _repository.GetAll();

            // Assert
            Assert.Equal(2, result.Count);

            Tracker? persistedFirst = result.FirstOrDefault(
                tracker => tracker.Id == firstTracker.Id);

            Tracker? persistedSecond = result.FirstOrDefault(
                tracker => tracker.Id == secondTracker.Id);

            Assert.NotNull(persistedFirst);
            Assert.NotNull(persistedSecond);

            Assert.Single(persistedFirst.Fields);
            Assert.Equal(2, persistedSecond.Fields.Count);

            Assert.False(persistedFirst.IsArchived);
            Assert.True(persistedSecond.IsArchived);
        }

        [Fact]
        public void GetAll_ShouldReturnEmptyListWhenNoTrackersExist()
        {
            // Act
            var result = _repository.GetAll();

            // Assert
            Assert.Empty(result);
        }

        [Fact]
        public void Update_ShouldSynchronizeTrackerAndFieldDefinitions()
        {
            // Arrange
            Tracker tracker = new("Daily habits");

            FieldDefinition checkbox = new(
                "Completed",
                FieldType.Checkbox,
                0);

            FieldDefinition duration = new(
                "Duration",
                FieldType.Duration,
                1);

            tracker.AddField(checkbox);
            tracker.AddField(duration);

            _repository.Add(tracker);

            // Modify the existing aggregate.
            tracker.UpdateDetails("Updated habits", "🚶", "A new description.");
            tracker.Archive();

            checkbox.Rename("Practice completed");
            checkbox.ChangeDisplayOrder(1);

            tracker.RemoveField(duration.Id);

            FieldDefinition notes = new(
                "Notes",
                FieldType.Text,
                0);

            tracker.AddField(notes);

            // Act
            _repository.Update(tracker);

            Tracker? result = _repository.GetById(tracker.Id);

            // Assert
            Assert.NotNull(result);

            Assert.Equal("Updated habits", result.Name);
            Assert.Equal("🚶", result.Icon);
            Assert.Equal("A new description.", result.Description);
            Assert.True(result.IsArchived);

            Assert.Equal(2, result.Fields.Count);

            Assert.Equal(notes.Id, result.Fields[0].Id);
            Assert.Equal("Notes", result.Fields[0].Name);
            Assert.Equal(0, result.Fields[0].DisplayOrder);

            Assert.Equal(checkbox.Id, result.Fields[1].Id);
            Assert.Equal("Practice completed", result.Fields[1].Name);
            Assert.Equal(1, result.Fields[1].DisplayOrder);
        }

        [Fact]
        public void Update_ShouldThrowWhenTrackerDoesNotExist()
        {
            // Arrange
            Tracker tracker = new("Unknown tracker");

            // Act & Assert
            Assert.Throws<KeyNotFoundException>(
                () => _repository.Update(tracker));
        }

        [Fact]
        public void Update_ShouldRollbackWhenRemovingFieldWithHistoricalResponses()
        {
            // Arrange
            Tracker tracker = new("Daily habits");

            FieldDefinition retainedField = new(
                "Completed",
                FieldType.Checkbox,
                0);

            FieldDefinition historicalField = new(
                "Duration",
                FieldType.Duration,
                1);

            tracker.AddField(retainedField);
            tracker.AddField(historicalField);

            _repository.Add(tracker);

            InsertHistoricalResponse(tracker.Id, historicalField);

            // Modify the aggregate.
            tracker.Rename("Updated habits");
            tracker.RemoveField(historicalField.Id);

            // Act
            Assert.Throws<InvalidOperationException>(
                () => _repository.Update(tracker));

            // Assert: the transaction must have rolled back.
            Tracker? result = _repository.GetById(tracker.Id);

            Assert.NotNull(result);

            Assert.Equal("Daily habits", result.Name);
            Assert.Equal(2, result.Fields.Count);

            Assert.Contains(
                result.Fields,
                field => field.Id == historicalField.Id);
        }

        [Fact]
        public void Remove_ShouldDeleteTrackerAndAllDependentData()
        {
            // Arrange
            Tracker tracker = new("Tracker to delete");
            FieldDefinition field = new("Notes", FieldType.Text, 0);
            tracker.AddField(field);
            _repository.Add(tracker);
            InsertHistoricalResponse(tracker.Id, field);

            // Act
            bool removed = _repository.Remove(tracker.Id);

            // Assert
            Assert.True(removed);
            Assert.Null(_repository.GetById(tracker.Id));
            Assert.Empty(_repository.GetAll());

            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT
                    (SELECT COUNT(*) FROM Trackers WHERE Id = $trackerId),
                    (SELECT COUNT(*) FROM FieldDefinitions WHERE TrackerId = $trackerId),
                    (SELECT COUNT(*) FROM Entries WHERE TrackerId = $trackerId),
                    (SELECT COUNT(*) FROM Responses WHERE TrackerId = $trackerId);
                """;
            command.Parameters.AddWithValue("$trackerId", tracker.Id.ToString("D"));

            using SqliteDataReader reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(0L, reader.GetInt64(0));
            Assert.Equal(0L, reader.GetInt64(1));
            Assert.Equal(0L, reader.GetInt64(2));
            Assert.Equal(0L, reader.GetInt64(3));
        }

        [Fact]
        public void Remove_ShouldReturnFalseWhenTrackerDoesNotExist()
        {
            // Act
            bool removed = _repository.Remove(Guid.NewGuid());

            // Assert
            Assert.False(removed);
        }

        [Fact]
        public void GetAll_ShouldRejectCorruptTrackerAndFieldIdentifiers()
        {
            Tracker tracker = new("Corrupt tracker");
            _repository.Add(tracker);

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand update = connection.CreateCommand();
                update.CommandText = "UPDATE Trackers SET Id = 'not-a-guid' WHERE Id = $id;";
                update.Parameters.AddWithValue("$id", tracker.Id.ToString("D"));
                update.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetAll());

            FieldDefinition field = new("Notes", FieldType.Text, 0);
            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand restore = connection.CreateCommand();
                restore.CommandText = "UPDATE Trackers SET Id = $id WHERE Id = 'not-a-guid';";
                restore.Parameters.AddWithValue("$id", tracker.Id.ToString("D"));
                restore.ExecuteNonQuery();

                tracker.AddField(field);
                _repository.Update(tracker);

                using SqliteCommand corruptField = connection.CreateCommand();
                corruptField.CommandText = "UPDATE FieldDefinitions SET Id = 'bad-field-id' WHERE Id = $id;";
                corruptField.Parameters.AddWithValue("$id", field.Id.ToString("D"));
                corruptField.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetAll());

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();

                using SqliteCommand restoreField = connection.CreateCommand();
                restoreField.CommandText = "UPDATE FieldDefinitions SET Id = $id WHERE Id = 'bad-field-id';";
                restoreField.Parameters.AddWithValue("$id", field.Id.ToString("D"));
                restoreField.ExecuteNonQuery();

                using SqliteCommand ignoreChecks = connection.CreateCommand();
                ignoreChecks.CommandText = "PRAGMA ignore_check_constraints = ON;";
                ignoreChecks.ExecuteNonQuery();

                using SqliteCommand corruptType = connection.CreateCommand();
                corruptType.CommandText =
                    "UPDATE FieldDefinitions SET FieldType = 'Unknown' WHERE Id = $id;";
                corruptType.Parameters.AddWithValue("$id", field.Id.ToString("D"));
                corruptType.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetAll());
        }

        [Fact]
        public void GetAll_ShouldRejectAFieldThatReferencesAnUnknownTracker()
        {
            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand insertOrphan = connection.CreateCommand();
                insertOrphan.CommandText =
                    """
                    PRAGMA foreign_keys = OFF;
                    INSERT INTO FieldDefinitions (Id, TrackerId, Name, FieldType, DisplayOrder)
                    VALUES ($id, $trackerId, 'Orphan', 'Text', 0);
                    """;
                insertOrphan.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
                insertOrphan.Parameters.AddWithValue("$trackerId", Guid.NewGuid().ToString("D"));
                insertOrphan.ExecuteNonQuery();
            }

            Assert.Throws<InvalidDataException>(() => _repository.GetAll());
        }

        [Fact]
        public void Update_ShouldRejectStoredFieldTypeMismatchAndIgnoredFieldDeletion()
        {
            Tracker tracker = new("Field mutation");
            FieldDefinition field = new("Notes", FieldType.Text, 0);
            tracker.AddField(field);
            _repository.Add(tracker);

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand corruptType = connection.CreateCommand();
                corruptType.CommandText =
                    """
                    PRAGMA ignore_check_constraints = ON;
                    UPDATE FieldDefinitions SET FieldType = 'Checkbox' WHERE Id = $id;
                    """;
                corruptType.Parameters.AddWithValue("$id", field.Id.ToString("D"));
                corruptType.ExecuteNonQuery();
            }

            Assert.Throws<InvalidOperationException>(() => _repository.Update(tracker));

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using SqliteCommand restoreTypeAndIgnoreDeletes = connection.CreateCommand();
                restoreTypeAndIgnoreDeletes.CommandText =
                    """
                    PRAGMA ignore_check_constraints = ON;
                    UPDATE FieldDefinitions SET FieldType = 'Text' WHERE Id = $id;
                    CREATE TRIGGER IgnoreFieldDeletes
                    BEFORE DELETE ON FieldDefinitions
                    BEGIN
                        SELECT RAISE(IGNORE);
                    END;
                    """;
                restoreTypeAndIgnoreDeletes.Parameters.AddWithValue("$id", field.Id.ToString("D"));
                restoreTypeAndIgnoreDeletes.ExecuteNonQuery();
            }

            tracker.RemoveField(field.Id);
            Assert.Throws<InvalidOperationException>(() => _repository.Update(tracker));
        }

        [Fact]
        public void PrivateFieldAndIdentifierGuards_ShouldRejectCorruptValues()
        {
            MethodInfo readGuid = typeof(SqliteTrackerRepository).GetMethod(
                "ReadGuid",
                BindingFlags.NonPublic | BindingFlags.Static)!;

            Assert.Throws<TargetInvocationException>(
                () => readGuid.Invoke(null, ["bad-guid", "Trackers.Id"]));
            Assert.Throws<TargetInvocationException>(
                () => readGuid.Invoke(null, [Guid.Empty.ToString("D"), "Trackers.Id"]));

            Guid valid = (Guid)readGuid.Invoke(
                null,
                [Guid.NewGuid().ToString("D"), "Trackers.Id"])!;
            Assert.NotEqual(Guid.Empty, valid);

            MethodInfo updateField = typeof(SqliteTrackerRepository).GetMethod(
                "UpdateFieldDefinition",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert.NotNull(updateField);

        }

        private void InsertHistoricalResponse(
            Guid trackerId,
            FieldDefinition field)
        {
            using SqliteConnection connection =
                _connectionFactory.CreateConnection();

            connection.Open();

            using SqliteTransaction transaction =
                connection.BeginTransaction();

            Guid entryId = Guid.NewGuid();

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;

                command.CommandText =
                    """
                    INSERT INTO Entries
                    (
                        Id,
                        TrackerId,
                        DateUtc
                    )
                    VALUES
                    (
                        $id,
                        $trackerId,
                        $dateUtc
                    );
                    """;

                command.Parameters.AddWithValue(
                    "$id",
                    entryId.ToString("D"));

                command.Parameters.AddWithValue(
                    "$trackerId",
                    trackerId.ToString("D"));

                command.Parameters.AddWithValue(
                    "$dateUtc",
                    DateTimeOffset.UtcNow.ToString(
                        "O",
                        CultureInfo.InvariantCulture));

                command.ExecuteNonQuery();
            }

            using (SqliteCommand command = connection.CreateCommand())
            {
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
                        NULL,
                        NULL,
                        NULL
                    );
                    """;

                command.Parameters.AddWithValue(
                    "$id",
                    Guid.NewGuid().ToString("D"));

                command.Parameters.AddWithValue(
                    "$entryId",
                    entryId.ToString("D"));

                command.Parameters.AddWithValue(
                    "$trackerId",
                    trackerId.ToString("D"));

                command.Parameters.AddWithValue(
                    "$fieldDefinitionId",
                    field.Id.ToString("D"));

                command.Parameters.AddWithValue(
                    "$fieldType",
                    field.Type.ToString());

                command.ExecuteNonQuery();
            }

            transaction.Commit();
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
