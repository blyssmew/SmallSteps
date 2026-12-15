// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Infrastructure.Persistence
{
    using System;
    using System.IO;
    using Microsoft.Data.Sqlite;

    /// <summary>
    /// Creates connections to the SmallSteps SQLite database.
    /// </summary>
    public sealed class SqliteConnectionFactory
    {
        private readonly string _connectionString;

        public SqliteConnectionFactory(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                throw new ArgumentException("A database file path is required.", nameof(databasePath));
            }

            string fullPath = Path.GetFullPath(databasePath);

            string? directoryPath = Path.GetDirectoryName(fullPath);

            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            SqliteConnectionStringBuilder builder = new()
            {
                DataSource = fullPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            };

            _connectionString = builder.ToString();
        }

        /// <summary>
        /// Creates a new unopened database connection.
        /// </summary>
        public SqliteConnection CreateConnection()
        {
            return new SqliteConnection(_connectionString);
        }
    }
}
