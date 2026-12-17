// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest;

using System;
using System.IO;
using Microsoft.Data.Sqlite;
using SmallSteps.Infrastructure.Persistence;

public sealed class SqliteConnectionFactoryTest : IDisposable
{
    private readonly string _directoryPath = Path.Combine(Path.GetTempPath(), "SmallSteps.ConnectionFactory.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Constructor_ShouldRejectMissingDatabasePath()
    {
        Assert.Throws<ArgumentException>(() => new SqliteConnectionFactory(null!));
        Assert.Throws<ArgumentException>(() => new SqliteConnectionFactory(string.Empty));
        Assert.Throws<ArgumentException>(() => new SqliteConnectionFactory("  "));
    }

    [Fact]
    public void Constructor_ShouldCreateParentDirectoryAndReturnUnopenedConnections()
    {
        string databasePath = Path.Combine(_directoryPath, "nested", "smallsteps.db");
        SqliteConnectionFactory factory = new(databasePath);

        Assert.True(Directory.Exists(Path.GetDirectoryName(databasePath)!));

        using SqliteConnection connection = factory.CreateConnection();
        Assert.Equal(System.Data.ConnectionState.Closed, connection.State);

        connection.Open();
        Assert.Equal(System.Data.ConnectionState.Open, connection.State);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys;";
        Assert.Equal(1L, command.ExecuteScalar());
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
