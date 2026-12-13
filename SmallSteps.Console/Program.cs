// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console
{
    using SmallSteps.Application.Entries;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Console.ConsoleUI;
    using SmallSteps.Console.Storage;

    internal class Program
    {
        private static void Main(string[] args)
        {
            // Repositories
            InMemoryTrackerRepository trackerRepository = new();
            InMemoryEntryRepository entryRepository = new();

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

            TrackerMenu trackerMenu = new(createTrackerUseCase, getAllTrackersUseCase, renameTrackerUseCase, archiveTrackerUseCase, restoreTrackerUseCase, entryMenu, historyMenu);

            ConsoleApp app = new(trackerMenu);
            app.Run();
        }
    }
}
