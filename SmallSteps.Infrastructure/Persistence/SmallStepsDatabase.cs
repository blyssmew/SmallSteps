
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Infrastructure.Persistence
{
    using System;
    using Microsoft.Data.Sqlite;

    /// <summary>
    /// Initializes and manages the SmallSteps database schema.
    /// </summary>
    public sealed class SmallStepsDatabase
    {
        private const int CurrentSchemaVersion = 2;

        private readonly SqliteConnectionFactory _connectionFactory;

        public SmallStepsDatabase(SqliteConnectionFactory connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(connectionFactory);

            _connectionFactory = connectionFactory;
        }

        /// <summary>
        /// Creates the database schema when it does not exist.
        /// </summary>
        public void Initialize()
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();

            connection.Open();

            using SqliteTransaction transaction = connection.BeginTransaction();

            int schemaVersion = GetSchemaVersion(connection, transaction);

            if (schemaVersion > CurrentSchemaVersion)
            {
                throw new NotSupportedException("The database was created with a newer schema version.");
            }

            if (schemaVersion == 0)
            {
                CreateSchema(connection, transaction);
                SetSchemaVersion(connection, transaction);
            }
            else if (schemaVersion == 1)
            {
                MigrateVersionOneToTwo(connection, transaction);
                SetSchemaVersion(connection, transaction);
            }
            else if (schemaVersion != CurrentSchemaVersion)
            {
                throw new NotSupportedException("No migration exists for this database schema version.");
            }

            transaction.Commit();
        }

        private static int GetSchemaVersion(SqliteConnection connection, SqliteTransaction transaction)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = "PRAGMA user_version;";

            return Convert.ToInt32(command.ExecuteScalar());
        }

        private static void SetSchemaVersion(SqliteConnection connection, SqliteTransaction transaction)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText = $"PRAGMA user_version = {CurrentSchemaVersion};";

            command.ExecuteNonQuery();
        }


        private static void MigrateVersionOneToTwo(
            SqliteConnection connection,
            SqliteTransaction transaction)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;
            command.CommandText =
                "ALTER TABLE Trackers ADD COLUMN Icon TEXT NOT NULL DEFAULT '✨';";
            command.ExecuteNonQuery();

            command.CommandText =
                "ALTER TABLE Trackers ADD COLUMN Description TEXT NOT NULL DEFAULT '';";
            command.ExecuteNonQuery();
        }

        private static void CreateSchema(SqliteConnection connection, SqliteTransaction transaction)
        {
            using SqliteCommand command = connection.CreateCommand();

            command.Transaction = transaction;

            command.CommandText =
            """
            CREATE TABLE Trackers
            (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL
                    CHECK (length(trim(Name)) > 0),
                IsArchived INTEGER NOT NULL
                    CHECK (IsArchived IN (0, 1)),
                Icon TEXT NOT NULL DEFAULT '✨',
                Description TEXT NOT NULL DEFAULT ''
            ) STRICT;

            CREATE TABLE FieldDefinitions
            (
                Id TEXT NOT NULL PRIMARY KEY,
                TrackerId TEXT NOT NULL,
                Name TEXT NOT NULL
                    CHECK (length(trim(Name)) > 0),
                FieldType TEXT NOT NULL
                    CHECK (FieldType IN ('Checkbox', 'Duration', 'Text')),
                DisplayOrder INTEGER NOT NULL
                    CHECK (DisplayOrder >= 0),

                UNIQUE (Id, TrackerId, FieldType),

                FOREIGN KEY (TrackerId)
                    REFERENCES Trackers(Id)
                    ON DELETE CASCADE
            ) STRICT;

            CREATE TABLE Entries
            (
                Id TEXT NOT NULL PRIMARY KEY,
                TrackerId TEXT NOT NULL,
                DateUtc TEXT NOT NULL,

                UNIQUE (Id, TrackerId),

                FOREIGN KEY (TrackerId)
                    REFERENCES Trackers(Id)
                    ON DELETE CASCADE
            ) STRICT;

            CREATE TABLE Responses
            (
                Id TEXT NOT NULL PRIMARY KEY,
                EntryId TEXT NOT NULL,
                TrackerId TEXT NOT NULL,
                FieldDefinitionId TEXT NOT NULL,
                FieldType TEXT NOT NULL
                    CHECK (FieldType IN ('Checkbox', 'Duration', 'Text')),

                ValueBoolean INTEGER NULL
                    CHECK (ValueBoolean IS NULL OR ValueBoolean IN (0, 1)),

                ValueInteger INTEGER NULL
                    CHECK (ValueInteger IS NULL OR ValueInteger >= 0),

                ValueText TEXT NULL,

                UNIQUE (EntryId, FieldDefinitionId),

                CHECK
                (
                    (ValueBoolean IS NULL
                        AND ValueInteger IS NULL
                        AND ValueText IS NULL)

                    OR

                    (FieldType = 'Checkbox'
                        AND ValueBoolean IS NOT NULL
                        AND ValueInteger IS NULL
                        AND ValueText IS NULL)

                    OR

                    (FieldType = 'Duration'
                        AND ValueBoolean IS NULL
                        AND ValueInteger IS NOT NULL
                        AND ValueText IS NULL)

                    OR

                    (FieldType = 'Text'
                        AND ValueBoolean IS NULL
                        AND ValueInteger IS NULL
                        AND ValueText IS NOT NULL)
                ),

                FOREIGN KEY (EntryId, TrackerId)
                    REFERENCES Entries(Id, TrackerId)
                    ON DELETE CASCADE,

                FOREIGN KEY (FieldDefinitionId, TrackerId, FieldType)
                    REFERENCES FieldDefinitions(Id, TrackerId, FieldType)
                    ON DELETE RESTRICT
            ) STRICT;

            CREATE INDEX IX_FieldDefinitions_TrackerId_DisplayOrder
                ON FieldDefinitions(TrackerId, DisplayOrder);

            CREATE INDEX IX_Entries_TrackerId_DateUtc
                ON Entries(TrackerId, DateUtc DESC);

            CREATE INDEX IX_Responses_FieldDefinition
                ON Responses(FieldDefinitionId, TrackerId, FieldType);
            """;

            command.ExecuteNonQuery();
        }
    }
}
