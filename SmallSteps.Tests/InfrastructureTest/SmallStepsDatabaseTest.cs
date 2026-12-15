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

            Assert.Equal(1L, versionCommand.ExecuteScalar());
        }

        [Fact]
        public void Initialize_ShouldBeSafeToCallMultipleTimes()
        {
            _database.Initialize();
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();

            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "PRAGMA user_version;";

            Assert.Equal(1L, command.ExecuteScalar());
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

        private SqliteConnection OpenConnection()
        {
            SqliteConnection connection =
                _connectionFactory.CreateConnection();

            connection.Open();

            return connection;
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();

            if (Directory.Exists(_directoryPath))
            {
                Directory.Delete(_directoryPath, recursive: true);
            }
        }

        [Fact]
        public void Initialize_ShouldCreateStrictTables()
        {
            _database.Initialize();

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "PRAGMA table_list;";

            HashSet<string> strictTables = [];

            using SqliteDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                string schema = reader.GetString(0);
                string name = reader.GetString(1);
                long isStrict = reader.GetInt64(5);

                if (schema == "main" &&
                    name is "Trackers"
                        or "FieldDefinitions"
                        or "Entries"
                        or "Responses" &&
                    isStrict == 1)
                {
                    strictTables.Add(name);
                }
            }

            Assert.Equal(4, strictTables.Count);
        }
    }
}
