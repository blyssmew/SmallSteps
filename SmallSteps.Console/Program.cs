// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Entries;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Console.ConsoleUI;
    using SmallSteps.Console.Storage;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Trackers;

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

            // Seed sample data for console testing
            SeedSampleData(createTrackerUseCase, addEntryUseCase, archiveTrackerUseCase);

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

        private static void SeedSampleData(
            CreateTrackerUseCase createTrackerUseCase,
            AddEntryUseCase addEntryUseCase,
            ArchiveTrackerUseCase archiveTrackerUseCase)
        {
            // Complete "Vocalisation" tracker with Checkbox, Duration, and Text fields
            List<FieldDefinition> vocalisationFields =
            [
                new("Completed Practice?", FieldType.Checkbox, 0),
                new("Duration", FieldType.Duration, 1),
                new("Notes", FieldType.Text, 2)
            ];

            Tracker vocalisationTracker = createTrackerUseCase.Execute("Vocalisation", vocalisationFields);

            addEntryUseCase.Execute(
                vocalisationTracker.Id,
                DateTimeOffset.Now.AddDays(-3),
                new Dictionary<Guid, object>
                {
                    [vocalisationFields[0].Id] = true,
                    [vocalisationFields[1].Id] = 15,
                    [vocalisationFields[2].Id] = "Gentle warm-ups and lip trills; voice felt slightly tired."
                });

            addEntryUseCase.Execute(
                vocalisationTracker.Id,
                DateTimeOffset.Now.AddDays(-1),
                new Dictionary<Guid, object>
                {
                    [vocalisationFields[0].Id] = true,
                    [vocalisationFields[1].Id] = 25,
                    [vocalisationFields[2].Id] = "Worked on resonance and pitch glides. Smooth session!"
                });

            // Entry with a skipped/unanswered field to test "Not answered" display
            addEntryUseCase.Execute(
                vocalisationTracker.Id,
                DateTimeOffset.Now,
                new Dictionary<Guid, object>
                {
                    [vocalisationFields[0].Id] = false,
                    [vocalisationFields[1].Id] = 0
                });

            //  Extra active tracker ("Daily Walk") for testing multi-tracker lists
            List<FieldDefinition> walkFields =
            [
                new("Went outside", FieldType.Checkbox, 0),
                new("Duration", FieldType.Duration, 1),
                new("Notes", FieldType.Text, 2)
            ];

            Tracker walkTracker = createTrackerUseCase.Execute("Daily Walk", walkFields);

            addEntryUseCase.Execute(
                walkTracker.Id,
                DateTimeOffset.Now.AddDays(-2),
                new Dictionary<Guid, object>
                {
                    [walkFields[0].Id] = true,
                    [walkFields[1].Id] = 35,
                    [walkFields[2].Id] = "Fresh air in the park."
                });

            // Example archived tracker to test "View archived trackers" & "Restore tracker"
            List<FieldDefinition> oldGoalFields =
            [
                new("Session completed", FieldType.Checkbox, 0),
                new("Duration", FieldType.Duration, 1)
            ];

            Tracker archivedTracker = createTrackerUseCase.Execute("Old Stretch Routine", oldGoalFields);
            archiveTrackerUseCase.Execute(archivedTracker.Id);
        }
    }
}
