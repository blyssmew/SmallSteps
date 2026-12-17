// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.ConsoleTest;

using System;
using System.Collections.Generic;
using System.Linq;
using SmallSteps.Console.Storage;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Trackers;

public sealed class ConsoleRepositoryTest
{
    [Fact]
    public void InMemoryTrackerRepository_ShouldAddRetrieveUpdateRemoveAndRejectInvalidOperations()
    {
        InMemoryTrackerRepository repository = new();
        Tracker tracker = new("Original");

        Assert.Empty(repository.GetAll());
        Assert.Null(repository.GetById(tracker.Id));
        Assert.False(repository.Remove(tracker.Id));
        Assert.Throws<ArgumentNullException>(() => repository.Add(null!));
        Assert.Throws<ArgumentNullException>(() => repository.Update(null!));

        repository.Add(tracker);
        Assert.Same(tracker, repository.GetById(tracker.Id));
        Assert.Single(repository.GetAll());
        Assert.Throws<ArgumentException>(() => repository.Add(tracker));

        Tracker updated = Tracker.Rehydrate(tracker.Id, "Updated", false, []);
        repository.Update(updated);
        Assert.Same(updated, repository.GetById(tracker.Id));
        Assert.Throws<KeyNotFoundException>(() => repository.Update(new Tracker("Missing")));

        Assert.True(repository.Remove(tracker.Id));
        Assert.False(repository.Remove(tracker.Id));
        Assert.Empty(repository.GetAll());
    }

    [Fact]
    public void InMemoryEntryRepository_ShouldAddFilterUpdateAndRemoveEntries()
    {
        InMemoryEntryRepository repository = new();
        Guid firstTrackerId = Guid.NewGuid();
        Guid secondTrackerId = Guid.NewGuid();
        Entry first = new(firstTrackerId, DateTimeOffset.UtcNow);
        Entry second = new(secondTrackerId, DateTimeOffset.UtcNow);

        Assert.Empty(repository.GetByTrackerId(firstTrackerId));
        Assert.False(repository.Remove(first.Id));
        Assert.Throws<ArgumentNullException>(() => repository.Add(null!));
        Assert.Throws<ArgumentNullException>(() => repository.Update(null!));

        repository.Add(first);
        repository.Add(second);
        Assert.Single(repository.GetByTrackerId(firstTrackerId));
        Assert.Same(first, repository.GetByTrackerId(firstTrackerId)[0]);

        Entry updated = Entry.Rehydrate(first.Id, firstTrackerId, DateTimeOffset.UtcNow.AddDays(1));
        repository.Update(updated);
        Assert.Same(updated, repository.GetByTrackerId(firstTrackerId)[0]);
        Assert.Throws<KeyNotFoundException>(() => repository.Update(new Entry(firstTrackerId, DateTimeOffset.UtcNow)));

        Assert.True(repository.Remove(first.Id));
        Assert.False(repository.Remove(first.Id));
        Assert.Empty(repository.GetByTrackerId(firstTrackerId));
        Assert.Single(repository.GetByTrackerId(secondTrackerId));
    }
}
