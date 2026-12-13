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

            // Entry UseCases
            AddEntryUseCase addEntryUseCase = new(
                trackerRepository,
                entryRepository);

            GetTrackerHistoryUseCase getTrackerHistoryUseCase = new(
                trackerRepository,
                entryRepository);

            // Console UI
            EntryMenu entryMenu = new(addEntryUseCase);
            HistoryMenu historyMenu = new(getTrackerHistoryUseCase);

            TrackerMenu trackerMenu = new(createTrackerUseCase, getAllTrackersUseCase, entryMenu, historyMenu);

            ConsoleApp app = new(trackerMenu);
            app.Run();
        }
    }
}
