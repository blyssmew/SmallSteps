// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using SmallSteps.Application.Entries;
using SmallSteps.Application.Trackers;
using SmallSteps.Desktop.Services;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Trackers;
using SmallSteps.Infrastructure.Persistence;
using SmallSteps.Infrastructure.Transfer;

/// <summary>
/// Creates an isolated real SQLite-backed desktop service graph for view-model tests.
/// The private DesktopServices constructor is invoked only from this test helper so
/// tests can use a temporary database without changing process-wide OS paths.
/// </summary>
internal sealed class DesktopTestHost : IDisposable
{
    private readonly string _directoryPath;

    public DesktopTestHost()
    {
        _directoryPath = Path.Combine(
            Path.GetTempPath(),
            "SmallSteps.Desktop.Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_directoryPath);

        string databasePath = Path.Combine(_directoryPath, "smallsteps.db");
        SqliteConnectionFactory factory = new(databasePath);
        SmallStepsDatabase database = new(factory);
        database.Initialize();

        DesktopPreferences preferences = new(Path.Combine(_directoryPath, "preferences", "settings.json"));
        SqliteTrackerRepository trackerRepository = new(factory);
        SqliteEntryRepository entryRepository = new(factory);

        object?[] arguments =
        [
            databasePath,
            preferences,
            new CreateTrackerUseCase(trackerRepository),
            new GetAllTrackersUseCase(trackerRepository),
            new UpdateTrackerDetailsUseCase(trackerRepository),
            new DeleteTrackerUseCase(trackerRepository),
            new ArchiveTrackerUseCase(trackerRepository),
            new RestoreTrackerUseCase(trackerRepository),
            new AddEntryUseCase(trackerRepository, entryRepository),
            new GetTrackerHistoryUseCase(trackerRepository, entryRepository),
            new UpdateEntryUseCase(trackerRepository, entryRepository),
            new DeleteEntryUseCase(trackerRepository, entryRepository),
            new SqliteDataTransferService(factory, trackerRepository, entryRepository)
        ];

        ConstructorInfo constructor = typeof(DesktopServices)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single();

        Services = (DesktopServices)constructor.Invoke(arguments);
    }

    public DesktopServices Services { get; }

    public void BlockPreferencesDirectory()
    {
        string preferencesDirectory = Path.Combine(_directoryPath, "preferences");
        string backupDirectory = Path.Combine(_directoryPath, "preferences-backup");

        if (!Directory.Exists(preferencesDirectory))
        {
            Directory.CreateDirectory(preferencesDirectory);
        }

        if (Directory.Exists(backupDirectory) || File.Exists(backupDirectory))
        {
            throw new InvalidOperationException("The preferences backup path is already in use.");
        }

        Directory.Move(preferencesDirectory, backupDirectory);
        File.WriteAllText(preferencesDirectory, "This file blocks the preferences directory.");
    }

    public Tracker CreateTracker(string name, params (string Name, FieldType Type)[] fields)
    {
        FieldDefinition[] definitions = fields
            .Select((field, index) => new FieldDefinition(field.Name, field.Type, index))
            .ToArray();

        return Services.CreateTracker.Execute(name, "✨", string.Empty, definitions);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}
