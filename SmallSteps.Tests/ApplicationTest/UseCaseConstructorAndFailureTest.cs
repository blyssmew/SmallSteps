// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.ApplicationTest;

using System;
using System.Collections.Generic;
using SmallSteps.Application.Abstractions;
using SmallSteps.Application.Entries;
using SmallSteps.Application.Trackers;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Trackers;
using SmallSteps.Tests.ApplicationTest.TestDoubles;

public sealed class UseCaseConstructorAndFailureTest
{
    [Fact]
    public void EntryUseCaseConstructors_ShouldRejectNullRepositories()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();

        Assert.Throws<ArgumentNullException>(() => new AddEntryUseCase(null!, entries));
        Assert.Throws<ArgumentNullException>(() => new AddEntryUseCase(trackers, null!));
        Assert.Throws<ArgumentNullException>(() => new DeleteEntryUseCase(null!, entries));
        Assert.Throws<ArgumentNullException>(() => new DeleteEntryUseCase(trackers, null!));
        Assert.Throws<ArgumentNullException>(() => new GetTrackerHistoryUseCase(null!, entries));
        Assert.Throws<ArgumentNullException>(() => new GetTrackerHistoryUseCase(trackers, null!));
    }

    [Fact]
    public void TrackerUseCaseConstructors_ShouldRejectNullRepositories()
    {
        InMemoryTrackerRepository trackers = new();

        Assert.Throws<ArgumentNullException>(() => new CreateTrackerUseCase(null!));
        Assert.Throws<ArgumentNullException>(() => new DeleteTrackerUseCase(null!));
        Assert.Throws<ArgumentNullException>(() => new GetAllTrackersUseCase(null!));
        Assert.Throws<ArgumentNullException>(() => new RenameTrackerUseCase(null!));
        Assert.Throws<ArgumentNullException>(() => new ArchiveTrackerUseCase(null!));
        Assert.Throws<ArgumentNullException>(() => new RestoreTrackerUseCase(null!));
        Assert.Throws<ArgumentNullException>(() => new UpdateTrackerDetailsUseCase(null!));

        Assert.Empty(new GetAllTrackersUseCase(trackers).Execute());
    }

    [Fact]
    public void DeleteEntryUseCase_ShouldReportWhenRepositoryCannotRemoveAnExistingEntry()
    {
        InMemoryTrackerRepository trackers = new();
        Tracker tracker = new("Delete failure");
        trackers.Add(tracker);
        Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
        IEntryRepository repository = new RemoveFailureEntryRepository(entry);
        DeleteEntryUseCase useCase = new(trackers, repository);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => useCase.Execute(tracker.Id, entry.Id));
        Assert.Contains("could not be deleted", exception.Message);
    }

    [Fact]
    public void TrackerUseCases_ShouldHandleRepeatedArchiveAndRestoreOperations()
    {
        InMemoryTrackerRepository trackers = new();
        Tracker tracker = new("Repeated transitions");
        trackers.Add(tracker);
        ArchiveTrackerUseCase archive = new(trackers);
        RestoreTrackerUseCase restore = new(trackers);

        Assert.True(archive.Execute(tracker.Id).IsArchived);
        Assert.True(archive.Execute(tracker.Id).IsArchived);
        Assert.False(restore.Execute(tracker.Id).IsArchived);
        Assert.False(restore.Execute(tracker.Id).IsArchived);
    }

    private sealed class RemoveFailureEntryRepository(Entry existingEntry) : IEntryRepository
    {
        public void Add(Entry entry) => throw new NotSupportedException();
        public bool Remove(Guid entryId) => false;
        public void Update(Entry entry) => throw new NotSupportedException();
        public IReadOnlyList<Entry> GetByTrackerId(Guid trackerId) =>
            existingEntry.TrackerId == trackerId ? [existingEntry] : [];
    }
}
