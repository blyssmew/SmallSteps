// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.ApplicationTest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SmallSteps.Application.Entries;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Tests.ApplicationTest.TestDoubles;
    using Xunit;

    public class CompleteWorkflowTest
    {
        [Fact]
        public void CompleteWorkflow_ShouldManageTrackerAndEntries()
        {
            // Arrange: Create repositories.
            InMemoryTrackerRepository trackerRepository = new();
            InMemoryEntryRepository entryRepository = new();

            // Arrange: Create UseCases.
            CreateTrackerUseCase createTracker = new(trackerRepository);
            GetAllTrackersUseCase getAllTrackers = new(trackerRepository);

            AddEntryUseCase addEntry = new(trackerRepository, entryRepository);
            GetTrackerHistoryUseCase getHistory = new(trackerRepository, entryRepository);
            UpdateEntryUseCase updateEntry = new(trackerRepository, entryRepository);
            DeleteEntryUseCase deleteEntry = new(trackerRepository, entryRepository);

            RenameTrackerUseCase renameTracker = new(trackerRepository);
            ArchiveTrackerUseCase archiveTracker = new(trackerRepository);
            RestoreTrackerUseCase restoreTracker = new(trackerRepository);

            // 1. Create a tracker.
            List<FieldDefinition> fields =
            [
                new("Did I practice?", FieldType.Checkbox, 0),
                new("Duration", FieldType.Duration, 1),
                new("Notes", FieldType.Text, 2)
            ];

            Tracker tracker = createTracker.Execute("Vocalisation", fields);

            Assert.Contains(tracker, getAllTrackers.Execute());

            // 2. Rename the tracker.
            renameTracker.Execute(tracker.Id, "Daily Vocalisation");

            Assert.Equal("Daily Vocalisation", tracker.Name);

            // 3. Create two entries.
            DateTimeOffset firstDate = new(
                2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

            DateTimeOffset secondDate = new(
                2026, 12, 11, 8, 0, 0, TimeSpan.Zero);

            Dictionary<Guid, object> firstAnswers = new()
            {
                [fields[0].Id] = true,
                [fields[1].Id] = 30,
                [fields[2].Id] = "Practiced pronunciation."
            };

            var firstEntry = addEntry.Execute(
                tracker.Id,
                firstDate,
                firstAnswers);

            Dictionary<Guid, object> secondAnswers = new()
            {
                [fields[0].Id] = false,
                [fields[1].Id] = 0,
                [fields[2].Id] = "Rest day."
            };

            var secondEntry = addEntry.Execute(
                tracker.Id,
                secondDate,
                secondAnswers);

            Assert.Equal(2, getHistory.Execute(tracker.Id).Count);

            // 4. Update the first entry.
            DateTimeOffset updatedDate = new(
                2026, 12, 12, 8, 0, 0, TimeSpan.Zero);

            Dictionary<Guid, object?> updatedAnswers = new()
            {
                [fields[0].Id] = false,
                [fields[2].Id] = null
            };

            updateEntry.Execute(
                tracker.Id,
                firstEntry.Id,
                updatedDate,
                updatedAnswers);

            Assert.Equal(updatedDate, firstEntry.Date);

            Assert.Equal(
                false,
                GetResponse(firstEntry, fields[0].Id).TryGetValue(out object? checkbox)
                    ? checkbox
                    : null);

            Assert.True(
                GetResponse(firstEntry, fields[1].Id).TryGetValue(out object? duration));

            Assert.Equal(30, duration);

            Assert.False(GetResponse(firstEntry, fields[2].Id).HasValue);

            // 5. Verify history ordering after updating the date.
            var history = getHistory.Execute(tracker.Id);

            Assert.Equal(2, history.Count);
            Assert.Equal(firstEntry.Id, history[0].Id);
            Assert.Equal(secondEntry.Id, history[1].Id);

            // 6. Archive the tracker.
            archiveTracker.Execute(tracker.Id);

            Assert.True(tracker.IsArchived);

            // Archived trackers cannot receive new entries.
            Assert.Throws<InvalidOperationException>(() =>
                addEntry.Execute(
                    tracker.Id,
                    DateTimeOffset.UtcNow,
                    new Dictionary<Guid, object>()));

            // Existing history remains accessible.
            Assert.Equal(2, getHistory.Execute(tracker.Id).Count);

            // 7. Restore the tracker.
            restoreTracker.Execute(tracker.Id);

            Assert.False(tracker.IsArchived);

            // 8. Add another entry after restoration.
            var thirdEntry = addEntry.Execute(
                tracker.Id,
                new DateTimeOffset(
                    2026, 12, 13, 8, 0, 0, TimeSpan.Zero),
                new Dictionary<Guid, object>
                {
                    [fields[0].Id] = true,
                    [fields[1].Id] = 45,
                    [fields[2].Id] = "Another practice session."
                });

            Assert.Equal(3, getHistory.Execute(tracker.Id).Count);

            // 9. Delete the second entry.
            deleteEntry.Execute(tracker.Id, secondEntry.Id);

            history = getHistory.Execute(tracker.Id);

            Assert.Equal(2, history.Count);
            Assert.DoesNotContain(
                history,
                entry => entry.Id == secondEntry.Id);

            Assert.Contains(history, entry => entry.Id == firstEntry.Id);
            Assert.Contains(history, entry => entry.Id == thirdEntry.Id);
        }

        private static Response GetResponse(
            SmallSteps.Domain.Entries.Entry entry,
            Guid fieldId)
        {
            return Assert.Single(
                entry.Responses,
                response => response.FieldDefinitionId == fieldId);
        }
    }
}
