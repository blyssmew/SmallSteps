// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console
{
    using System;
    using System.IO;
    using SmallSteps.Application.Entries;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Console.ConsoleUI;
    using SmallSteps.Infrastructure.Persistence;

    public sealed class Program
    {
        private static Func<string> _localApplicationDataPathProvider =
            () => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        public static void Main(string[] args)
        {
            // Store user data outside the project/build directory.
            string databasePath = Path.Combine(_localApplicationDataPathProvider(), "SmallSteps", "smallsteps.db");
            Run(databasePath);
        }

        public static void Run(string databasePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

            // Initialize the database schema before creating repositories.
            SqliteConnectionFactory connectionFactory = new(databasePath);
            SmallStepsDatabase database = new(connectionFactory);
            database.Initialize();

            // Persistent repositories.
            SqliteTrackerRepository trackerRepository = new(connectionFactory);
            SqliteEntryRepository entryRepository = new(connectionFactory);

            // Tracker UseCases
            CreateTrackerUseCase createTrackerUseCase = new(trackerRepository);
            GetAllTrackersUseCase getAllTrackersUseCase = new(trackerRepository);
            RenameTrackerUseCase renameTrackerUseCase = new(trackerRepository);
            ArchiveTrackerUseCase archiveTrackerUseCase = new(trackerRepository);
            RestoreTrackerUseCase restoreTrackerUseCase = new(trackerRepository);

            // Entry UseCases
            AddEntryUseCase addEntryUseCase = new(trackerRepository, entryRepository);
            GetTrackerHistoryUseCase getTrackerHistoryUseCase = new(trackerRepository, entryRepository);
            UpdateEntryUseCase updateEntryUseCase = new(trackerRepository, entryRepository);
            DeleteEntryUseCase deleteEntryUseCase = new(trackerRepository, entryRepository);

            // Console UI
            EntryMenu entryMenu = new(addEntryUseCase, updateEntryUseCase);
            EntryDetailMenu entryDetailMenu = new(entryMenu, deleteEntryUseCase);
            HistoryMenu historyMenu = new(getTrackerHistoryUseCase, entryDetailMenu);
            TrackerMenu trackerMenu = new(
                createTrackerUseCase,
                getAllTrackersUseCase,
                renameTrackerUseCase,
                archiveTrackerUseCase,
                restoreTrackerUseCase,
                entryMenu,
                historyMenu);

            ConsoleApp app = new(trackerMenu);
            app.Run();
        }
    }
}
