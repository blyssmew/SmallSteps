// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.Services;

using System;
using System.IO;
using SmallSteps.Application.Abstractions;
using SmallSteps.Application.Entries;
using SmallSteps.Application.Trackers;
using SmallSteps.Infrastructure.Persistence;

/// <summary>
/// Creates and owns the application's persistence and use-case services.
/// </summary>
public sealed class DesktopServices
{
    private DesktopServices(
        string databasePath,
        CreateTrackerUseCase createTracker,
        GetAllTrackersUseCase getAllTrackers,
        UpdateTrackerDetailsUseCase updateTrackerDetails,
        ArchiveTrackerUseCase archiveTracker,
        RestoreTrackerUseCase restoreTracker,
        AddEntryUseCase addEntry,
        GetTrackerHistoryUseCase getTrackerHistory,
        UpdateEntryUseCase updateEntry,
        DeleteEntryUseCase deleteEntry)
    {
        DatabasePath = databasePath;
        CreateTracker = createTracker;
        GetAllTrackers = getAllTrackers;
        UpdateTrackerDetails = updateTrackerDetails;
        ArchiveTracker = archiveTracker;
        RestoreTracker = restoreTracker;
        AddEntry = addEntry;
        GetTrackerHistory = getTrackerHistory;
        UpdateEntry = updateEntry;
        DeleteEntry = deleteEntry;
    }

    public string DatabasePath { get; }

    public CreateTrackerUseCase CreateTracker { get; }
    public GetAllTrackersUseCase GetAllTrackers { get; }
    public UpdateTrackerDetailsUseCase UpdateTrackerDetails { get; }
    public ArchiveTrackerUseCase ArchiveTracker { get; }
    public RestoreTrackerUseCase RestoreTracker { get; }

    public AddEntryUseCase AddEntry { get; }
    public GetTrackerHistoryUseCase GetTrackerHistory { get; }
    public UpdateEntryUseCase UpdateEntry { get; }
    public DeleteEntryUseCase DeleteEntry { get; }

    public static DesktopServices CreateDefault()
    {
        string localApplicationData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localApplicationData))
        {
            throw new InvalidOperationException(
                "The local application data directory could not be determined.");
        }

        string dataDirectory = Path.Combine(localApplicationData, "SmallSteps");
        string databasePath = Path.Combine(dataDirectory, "smallsteps.db");

        SqliteConnectionFactory connectionFactory = new(databasePath);
        SmallStepsDatabase database = new(connectionFactory);
        database.Initialize();

        ITrackerRepository trackerRepository = new SqliteTrackerRepository(connectionFactory);
        IEntryRepository entryRepository = new SqliteEntryRepository(connectionFactory);

        return new DesktopServices(
            databasePath,
            new CreateTrackerUseCase(trackerRepository),
            new GetAllTrackersUseCase(trackerRepository),
            new UpdateTrackerDetailsUseCase(trackerRepository),
            new ArchiveTrackerUseCase(trackerRepository),
            new RestoreTrackerUseCase(trackerRepository),
            new AddEntryUseCase(trackerRepository, entryRepository),
            new GetTrackerHistoryUseCase(trackerRepository, entryRepository),
            new UpdateEntryUseCase(trackerRepository, entryRepository),
            new DeleteEntryUseCase(trackerRepository, entryRepository));
    }
}
