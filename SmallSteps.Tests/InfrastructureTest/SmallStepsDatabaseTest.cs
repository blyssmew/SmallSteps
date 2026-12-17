// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using Microsoft.Data.Sqlite;
    using SmallSteps.Infrastructure.Persistence;

    public sealed class SmallStepsDatabaseTest : IDisposable
    {
        private readonly string _directoryPath;
        private readonly string _databasePath;

        private readonly SqliteConnectionFactory _connectionFactory;
        private readonly SmallStepsDatabase _database;

        public SmallStepsDatabaseTest()
        {
            _directoryPath = Path.Combine(
                Path.GetTempPath(),
                "SmallSteps.Tests",
                Guid.NewGuid().ToString("N"));

            _databasePath = Path.Combine(
                _directoryPath,
                "data",
                "smallsteps.db");

            _connectionFactory = new SqliteConnectionFactory(_databasePath);
            _database = new SmallStepsDatabase(_connectionFactory);
        }

        [Fact]
        public void Initialize_ShouldCreateDatabaseAndSchema()
        {
            _database.Initialize();

            Assert.True(File.Exists(_databasePath));
            Assert.True(Directory.Exists(Path.GetDirectoryName(_databasePath)!));

            using SqliteConnection connection = OpenConnection();

            using SqliteCommand command = connection.CreateCommand();

            command.CommandText =
                """
                SELECT name
                FROM sqlite_master
                WHERE type = 'table'
                  AND name NOT LIKE 'sqlite_%'
                ORDER BY name;
                """;

            List<string> tableNames = [];

            using SqliteDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                tableNames.Add(reader.GetString(0));
            }

            Assert.Equal(
                new[]
                {
                    "Entries",
                    "FieldDefinitions",
                    "Responses",
                    "Trackers"
                },
                tableNames);

            reader.Close();

            using SqliteCommand versionCommand = connection.CreateCommand();

            versionCommand.CommandText = "PRAGMA user_version;";

            Assert.Equal(2L, versionCommand.ExecuteScalar());
        }

        [Fact]
        public void Initialize_ShouldBeSafeToCallMultipleTimes()
        {
            _database.Initialize();
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();

            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "PRAGMA user_version;";

            Assert.Equal(2L, command.ExecuteScalar());
        }

        [Fact]
        public void Initialize_ShouldMigrateVersionOneAndPreserveExistingTrackerAndEntryData()
        {
            Guid trackerId = Guid.NewGuid();
            Guid fieldId = Guid.NewGuid();
            Guid entryId = Guid.NewGuid();
            Guid responseId = Guid.NewGuid();
            const string entryDate = "2026-12-16T12:00:00.0000000+00:00";

            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();

                using (SqliteCommand createCommand = connection.CreateCommand())
                {
                    createCommand.CommandText =
                        """
                        CREATE TABLE Trackers
                        (
                            Id TEXT NOT NULL PRIMARY KEY,
                            Name TEXT NOT NULL CHECK (length(trim(Name)) > 0),
                            IsArchived INTEGER NOT NULL CHECK (IsArchived IN (0, 1))
                        ) STRICT;

                        CREATE TABLE FieldDefinitions
                        (
                            Id TEXT NOT NULL PRIMARY KEY,
                            TrackerId TEXT NOT NULL,
                            Name TEXT NOT NULL CHECK (length(trim(Name)) > 0),
                            FieldType TEXT NOT NULL CHECK (FieldType IN ('Checkbox', 'Duration', 'Text')),
                            DisplayOrder INTEGER NOT NULL CHECK (DisplayOrder >= 0),
                            UNIQUE (Id, TrackerId, FieldType),
                            FOREIGN KEY (TrackerId) REFERENCES Trackers(Id) ON DELETE CASCADE
                        ) STRICT;

                        CREATE TABLE Entries
                        (
                            Id TEXT NOT NULL PRIMARY KEY,
                            TrackerId TEXT NOT NULL,
                            DateUtc TEXT NOT NULL,
                            UNIQUE (Id, TrackerId),
                            FOREIGN KEY (TrackerId) REFERENCES Trackers(Id) ON DELETE CASCADE
                        ) STRICT;

                        CREATE TABLE Responses
                        (
                            Id TEXT NOT NULL PRIMARY KEY,
                            EntryId TEXT NOT NULL,
                            TrackerId TEXT NOT NULL,
                            FieldDefinitionId TEXT NOT NULL,
                            FieldType TEXT NOT NULL CHECK (FieldType IN ('Checkbox', 'Duration', 'Text')),
                            ValueBoolean INTEGER NULL CHECK (ValueBoolean IS NULL OR ValueBoolean IN (0, 1)),
                            ValueInteger INTEGER NULL CHECK (ValueInteger IS NULL OR ValueInteger >= 0),
                            ValueText TEXT NULL,
                            UNIQUE (EntryId, FieldDefinitionId),
                            CHECK
                            (
                                (ValueBoolean IS NULL AND ValueInteger IS NULL AND ValueText IS NULL)
                                OR
                                (FieldType = 'Checkbox' AND ValueBoolean IS NOT NULL AND ValueInteger IS NULL AND ValueText IS NULL)
                                OR
                                (FieldType = 'Duration' AND ValueBoolean IS NULL AND ValueInteger IS NOT NULL AND ValueText IS NULL)
                                OR
                                (FieldType = 'Text' AND ValueBoolean IS NULL AND ValueInteger IS NULL AND ValueText IS NOT NULL)
                            ),
                            FOREIGN KEY (EntryId, TrackerId) REFERENCES Entries(Id, TrackerId) ON DELETE CASCADE,
                            FOREIGN KEY (FieldDefinitionId, TrackerId, FieldType)
                                REFERENCES FieldDefinitions(Id, TrackerId, FieldType) ON DELETE RESTRICT
                        ) STRICT;
                        """;
                    createCommand.ExecuteNonQuery();
                }

                using (SqliteCommand insertCommand = connection.CreateCommand())
                {
                    insertCommand.CommandText =
                        """
                        INSERT INTO Trackers (Id, Name, IsArchived)
                        VALUES ($trackerId, 'Existing tracker', 0);

                        INSERT INTO FieldDefinitions (Id, TrackerId, Name, FieldType, DisplayOrder)
                        VALUES ($fieldId, $trackerId, 'Notes', 'Text', 0);

                        INSERT INTO Entries (Id, TrackerId, DateUtc)
                        VALUES ($entryId, $trackerId, $entryDate);

                        INSERT INTO Responses (Id, EntryId, TrackerId, FieldDefinitionId, FieldType, ValueText)
                        VALUES ($responseId, $entryId, $trackerId, $fieldId, 'Text', 'Keep this response');
                        """;
                    insertCommand.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
                    insertCommand.Parameters.AddWithValue("$fieldId", fieldId.ToString("D"));
                    insertCommand.Parameters.AddWithValue("$entryId", entryId.ToString("D"));
                    insertCommand.Parameters.AddWithValue("$responseId", responseId.ToString("D"));
                    insertCommand.Parameters.AddWithValue("$entryDate", entryDate);
                    insertCommand.ExecuteNonQuery();
                }

                using SqliteCommand legacyVersionCommand = connection.CreateCommand();
                legacyVersionCommand.CommandText = "PRAGMA user_version = 1;";
                legacyVersionCommand.ExecuteNonQuery();
            }

            _database.Initialize();

            using SqliteConnection migratedConnection = OpenConnection();

            using (SqliteCommand trackerCommand = migratedConnection.CreateCommand())
            {
                trackerCommand.CommandText =
                    """
                    SELECT Name, IsArchived, Icon, Description
                    FROM Trackers
                    WHERE Id = $id;
                    """;
                trackerCommand.Parameters.AddWithValue("$id", trackerId.ToString("D"));

                using SqliteDataReader reader = trackerCommand.ExecuteReader();

                Assert.True(reader.Read());
                Assert.Equal("Existing tracker", reader.GetString(0));
                Assert.Equal(0L, reader.GetInt64(1));
                Assert.Equal("✨", reader.GetString(2));
                Assert.Equal(string.Empty, reader.GetString(3));
            }

            using (SqliteCommand responseCommand = migratedConnection.CreateCommand())
            {
                responseCommand.CommandText =
                    """
                    SELECT e.DateUtc, f.Name, r.ValueText
                    FROM Entries e
                    INNER JOIN Responses r ON r.EntryId = e.Id
                    INNER JOIN FieldDefinitions f ON f.Id = r.FieldDefinitionId
                    WHERE e.Id = $entryId AND r.Id = $responseId;
                    """;
                responseCommand.Parameters.AddWithValue("$entryId", entryId.ToString("D"));
                responseCommand.Parameters.AddWithValue("$responseId", responseId.ToString("D"));

                using SqliteDataReader reader = responseCommand.ExecuteReader();

                Assert.True(reader.Read());
                Assert.Equal(entryDate, reader.GetString(0));
                Assert.Equal("Notes", reader.GetString(1));
                Assert.Equal("Keep this response", reader.GetString(2));
            }

            using SqliteCommand versionCommand = migratedConnection.CreateCommand();
            versionCommand.CommandText = "PRAGMA user_version;";
            Assert.Equal(2L, versionCommand.ExecuteScalar());

            // Verify the upgraded database is readable through the actual repositories.
            SqliteTrackerRepository trackerRepository = new(_connectionFactory);
            var migratedTracker = trackerRepository.GetById(trackerId);

            Assert.NotNull(migratedTracker);
            Assert.Equal("✨", migratedTracker.Icon);
            Assert.Equal(string.Empty, migratedTracker.Description);
            Assert.Single(migratedTracker.Fields);

            SqliteEntryRepository entryRepository = new(_connectionFactory);
            var migratedHistory = entryRepository.GetByTrackerId(trackerId);

            Assert.Single(migratedHistory);
            Assert.Single(migratedHistory[0].Responses);
            Assert.True(migratedHistory[0].Responses[0].TryGetValue(out object? migratedValue));
            Assert.Equal("Keep this response", migratedValue);
        }

        [Fact]
        public void Connection_ShouldEnableForeignKeys()
        {
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();

            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "PRAGMA foreign_keys;";

            Assert.Equal(1L, command.ExecuteScalar());
        }

        [Fact]
        public void Connection_ShouldEnforceForeignKeys()
        {
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();

            using SqliteCommand command = connection.CreateCommand();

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
                    'Exercise',
                    'Checkbox',
                    0
                );
                """;

            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));

            command.Parameters.AddWithValue("$trackerId", Guid.NewGuid().ToString("D"));

            Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        }

        [Fact]
        public void Initialize_ShouldRejectNewerSchemaVersion()
        {
            using (SqliteConnection connection =
                _connectionFactory.CreateConnection())
            {
                connection.Open();

                using SqliteCommand command = connection.CreateCommand();

                command.CommandText = "PRAGMA user_version = 99;";
                command.ExecuteNonQuery();
            }

            Assert.Throws<NotSupportedException>(() => _database.Initialize());
        }

        [Fact]
        public void Constructor_ShouldRejectNullConnectionFactory()
        {
            Assert.Throws<ArgumentNullException>(() => new SmallStepsDatabase(null!));
        }

        [Fact]
        public void Initialize_ShouldRejectUnsupportedNegativeSchemaVersion()
        {
            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();

                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version = -1;";
                command.ExecuteNonQuery();
            }

            Assert.Throws<NotSupportedException>(() => _database.Initialize());

            using SqliteConnection verificationConnection = OpenConnection();
            using SqliteCommand verificationCommand = verificationConnection.CreateCommand();
            verificationCommand.CommandText = "PRAGMA user_version;";

            Assert.Equal(-1L, verificationCommand.ExecuteScalar());
        }

        [Fact]
        public void Initialize_ShouldRollbackFailedVersionOneMigration()
        {
            // Mark an empty database as version one. The migration must fail because
            // the legacy Trackers table is missing, and the transaction must roll back.
            using (SqliteConnection connection = _connectionFactory.CreateConnection())
            {
                connection.Open();

                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version = 1;";
                command.ExecuteNonQuery();
            }

            Assert.Throws<SqliteException>(() => _database.Initialize());

            using SqliteConnection verificationConnection = OpenConnection();
            using SqliteCommand versionCommand = verificationConnection.CreateCommand();
            versionCommand.CommandText = "PRAGMA user_version;";

            Assert.Equal(1L, versionCommand.ExecuteScalar());

            using SqliteCommand tableCommand = verificationConnection.CreateCommand();
            tableCommand.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Trackers';";

            Assert.Equal(0L, tableCommand.ExecuteScalar());
        }

        [Fact]
        public void Initialize_ShouldCreateExpectedIndexes()
        {
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText =
                "SELECT name FROM sqlite_master WHERE type = 'index' AND name NOT LIKE 'sqlite_%';";

            HashSet<string> actualIndexes = [];
            using SqliteDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                actualIndexes.Add(reader.GetString(0));
            }

            HashSet<string> expectedIndexes =
            [
                "IX_FieldDefinitions_TrackerId_DisplayOrder",
                "IX_Entries_TrackerId_DateUtc",
                "IX_Responses_FieldDefinition"
            ];

            Assert.True(expectedIndexes.SetEquals(actualIndexes));
        }

        [Fact]
        public void Schema_ShouldApplyTrackerDefaults()
        {
            _database.Initialize();

            Guid trackerId = Guid.NewGuid();
            InsertTracker(trackerId, "Default values tracker");

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT Icon, Description FROM Trackers WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", trackerId.ToString("D"));

            using SqliteDataReader reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal("✨", reader.GetString(0));
            Assert.Equal(string.Empty, reader.GetString(1));
            Assert.False(reader.Read());
        }

        [Fact]
        public void Schema_ShouldRejectInvalidTrackerAndFieldDefinitionValues()
        {
            _database.Initialize();

            Assert.Throws<SqliteException>(() => InsertTracker(Guid.NewGuid(), "   "));
            Assert.Throws<SqliteException>(() => InsertTracker(Guid.NewGuid(), "Invalid archive", 2));

            Guid trackerId = Guid.NewGuid();
            InsertTracker(trackerId, "Valid tracker");

            Assert.Throws<SqliteException>(() => InsertField(
                trackerId,
                Guid.NewGuid(),
                "   ",
                "Text",
                0));

            Assert.Throws<SqliteException>(() => InsertField(
                trackerId,
                Guid.NewGuid(),
                "Unsupported type",
                "Number",
                0));

            Assert.Throws<SqliteException>(() => InsertField(
                trackerId,
                Guid.NewGuid(),
                "Negative order",
                "Text",
                -1));
        }

        [Fact]
        public void Schema_ShouldRejectEntriesWithoutAnExistingTracker()
        {
            _database.Initialize();

            Assert.Throws<SqliteException>(() => InsertEntry(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "2026-12-16T12:00:00.0000000+00:00"));
        }

        [Fact]
        public void Schema_ShouldEnforceResponseTypesChecksAndUniqueness()
        {
            _database.Initialize();

            Guid trackerId = Guid.NewGuid();
            Guid checkboxFieldId = Guid.NewGuid();
            Guid durationFieldId = Guid.NewGuid();
            Guid textFieldId = Guid.NewGuid();
            Guid entryId = Guid.NewGuid();

            InsertTracker(trackerId, "Response constraints tracker");
            InsertField(trackerId, checkboxFieldId, "Completed", "Checkbox", 0);
            InsertField(trackerId, durationFieldId, "Duration", "Duration", 1);
            InsertField(trackerId, textFieldId, "Notes", "Text", 2);
            InsertEntry(entryId, trackerId, "2026-12-16T12:00:00.0000000+00:00");

            // The scalar value must match the declared field type and its constraints.
            Assert.Throws<SqliteException>(() => InsertResponse(
                Guid.NewGuid(), entryId, trackerId, checkboxFieldId, "Checkbox", valueBoolean: 2));

            Assert.Throws<SqliteException>(() => InsertResponse(
                Guid.NewGuid(), entryId, trackerId, checkboxFieldId, "Checkbox", valueInteger: 5));

            Assert.Throws<SqliteException>(() => InsertResponse(
                Guid.NewGuid(), entryId, trackerId, checkboxFieldId, "Duration", valueInteger: 5));

            Assert.Throws<SqliteException>(() => InsertResponse(
                Guid.NewGuid(), entryId, trackerId, durationFieldId, "Duration", valueInteger: -1));

            Assert.Throws<SqliteException>(() => InsertResponse(
                Guid.NewGuid(), entryId, trackerId, textFieldId, "Unknown", valueText: "Invalid type"));

            // A response may be unanswered (all value columns NULL), or contain a
            // single value of the matching type.
            Guid unansweredResponseId = Guid.NewGuid();
            InsertResponse(unansweredResponseId, entryId, trackerId, textFieldId, "Text");

            Guid checkboxResponseId = Guid.NewGuid();
            Guid durationResponseId = Guid.NewGuid();
            Guid textResponseId = Guid.NewGuid();

            InsertResponse(checkboxResponseId, entryId, trackerId, checkboxFieldId, "Checkbox", valueBoolean: 1);
            InsertResponse(durationResponseId, entryId, trackerId, durationFieldId, "Duration", valueInteger: 0);

            // The unanswered text response above owns this entry/field pair, so a
            // second response for that same pair must be rejected.
            Assert.Throws<SqliteException>(() => InsertResponse(
                textResponseId, entryId, trackerId, textFieldId, "Text", valueText: "Duplicate"));

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM Responses WHERE EntryId = $entryId;";
            command.Parameters.AddWithValue("$entryId", entryId.ToString("D"));

            Assert.Equal(3L, command.ExecuteScalar());
        }

        [Fact]
        public void Schema_ShouldRestrictDeletingReferencedFieldsAndCascadeEntryResponses()
        {
            _database.Initialize();

            Guid trackerId = Guid.NewGuid();
            Guid fieldId = Guid.NewGuid();
            Guid entryId = Guid.NewGuid();
            Guid responseId = Guid.NewGuid();

            InsertTracker(trackerId, "Relationship tracker");
            InsertField(trackerId, fieldId, "Notes", "Text", 0);
            InsertEntry(entryId, trackerId, "2026-12-16T12:00:00.0000000+00:00");
            InsertResponse(responseId, entryId, trackerId, fieldId, "Text", valueText: "Keep until entry deletion");

            Assert.Throws<SqliteException>(() => ExecuteNonQuery(
                "DELETE FROM FieldDefinitions WHERE Id = $id;",
                ("$id", fieldId.ToString("D"))));

            ExecuteNonQuery(
                "DELETE FROM Entries WHERE Id = $id;",
                ("$id", entryId.ToString("D")));

            Assert.Equal(0L, ExecuteScalar(
                "SELECT COUNT(*) FROM Responses WHERE Id = $id;",
                ("$id", responseId.ToString("D"))));

            // Once its response has been cascade-deleted with the entry, the field
            // is no longer protected by the ON DELETE RESTRICT relationship.
            Assert.Equal(1, ExecuteNonQuery(
                "DELETE FROM FieldDefinitions WHERE Id = $id;",
                ("$id", fieldId.ToString("D"))));
        }

        [Fact]
        public void Initialize_ShouldCreateStrictTables()
        {
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_list;";

            HashSet<string> expectedTables = ["Trackers", "FieldDefinitions", "Entries", "Responses"];
            HashSet<string> actualStrictTables = [];

            using SqliteDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                string schema = reader.GetString(0);
                string name = reader.GetString(1);
                long isStrict = reader.GetInt64(5);

                if (schema == "main" && expectedTables.Contains(name) && isStrict == 1)
                {
                    actualStrictTables.Add(name);
                }
            }

            Assert.True(expectedTables.SetEquals(actualStrictTables));
        }

        private SqliteConnection OpenConnection()
        {
            SqliteConnection connection =
                _connectionFactory.CreateConnection();

            connection.Open();

            return connection;
        }

        private void InsertTracker(Guid trackerId, string name, long isArchived = 0)
        {
            ExecuteNonQuery(
                "INSERT INTO Trackers (Id, Name, IsArchived) VALUES ($id, $name, $isArchived);",
                ("$id", trackerId.ToString("D")),
                ("$name", name),
                ("$isArchived", isArchived));
        }

        private void InsertField(Guid trackerId, Guid fieldId, string name, string fieldType, int displayOrder)
        {
            ExecuteNonQuery(
                "INSERT INTO FieldDefinitions (Id, TrackerId, Name, FieldType, DisplayOrder) " +
                "VALUES ($id, $trackerId, $name, $fieldType, $displayOrder);",
                ("$id", fieldId.ToString("D")),
                ("$trackerId", trackerId.ToString("D")),
                ("$name", name),
                ("$fieldType", fieldType),
                ("$displayOrder", displayOrder));
        }

        private void InsertEntry(Guid entryId, Guid trackerId, string dateUtc)
        {
            ExecuteNonQuery(
                "INSERT INTO Entries (Id, TrackerId, DateUtc) VALUES ($id, $trackerId, $dateUtc);",
                ("$id", entryId.ToString("D")),
                ("$trackerId", trackerId.ToString("D")),
                ("$dateUtc", dateUtc));
        }

        private void InsertResponse(
            Guid responseId,
            Guid entryId,
            Guid trackerId,
            Guid fieldId,
            string fieldType,
            object? valueBoolean = null,
            object? valueInteger = null,
            object? valueText = null)
        {
            ExecuteNonQuery(
                "INSERT INTO Responses " +
                "(Id, EntryId, TrackerId, FieldDefinitionId, FieldType, ValueBoolean, ValueInteger, ValueText) " +
                "VALUES ($id, $entryId, $trackerId, $fieldId, $fieldType, $valueBoolean, $valueInteger, $valueText);",
                ("$id", responseId.ToString("D")),
                ("$entryId", entryId.ToString("D")),
                ("$trackerId", trackerId.ToString("D")),
                ("$fieldId", fieldId.ToString("D")),
                ("$fieldType", fieldType),
                ("$valueBoolean", valueBoolean ?? DBNull.Value),
                ("$valueInteger", valueInteger ?? DBNull.Value),
                ("$valueText", valueText ?? DBNull.Value));
        }

        private int ExecuteNonQuery(string commandText, params (string Name, object Value)[] parameters)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = commandText;

            foreach ((string name, object value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            return command.ExecuteNonQuery();
        }

        private object? ExecuteScalar(string commandText, params (string Name, object Value)[] parameters)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = commandText;

            foreach ((string name, object value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            return command.ExecuteScalar();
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
