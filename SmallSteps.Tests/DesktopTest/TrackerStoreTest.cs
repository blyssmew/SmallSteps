// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.Collections.Generic;
using System.Linq;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Trackers;

public sealed class TrackerStoreTest
{
    [Fact]
    public void Constructor_ShouldRejectNullDependencies()
    {
        using DesktopTestHost host = new();

        Assert.Throws<ArgumentNullException>(() => new TrackerStore(null!, (_, _) => { }));
        Assert.Throws<ArgumentNullException>(() => new TrackerStore(host.Services, null!));
    }

    [Fact]
    public void ConstructorAndReload_ShouldLoadTrackersPreserveItemsAndPruneStalePins()
    {
        using DesktopTestHost host = new();
        Tracker beta = host.CreateTracker("Beta", ("Notes", FieldType.Text));
        Tracker alpha = host.CreateTracker("Alpha", ("Completed", FieldType.Checkbox));
        Guid staleId = Guid.NewGuid();
        host.Services.Preferences.SetTrackerPinned(beta.Id, true);
        host.Services.Preferences.SetTrackerPinned(staleId, true);

        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });

        Assert.Equal(new[] { "Alpha", "Beta" }, store.Trackers.Select(item => item.Name));
        TrackerItemViewModel betaItem = Assert.Single(store.Trackers, item => item.Id == beta.Id);
        Assert.True(betaItem.IsPinned);
        Assert.Same(betaItem, store.PinnedTrackers.Single());

        store.Reload();

        Assert.Same(betaItem, store.Trackers.Single(item => item.Id == beta.Id));
        Assert.False(host.Services.Preferences.IsTrackerPinned(staleId));
        Assert.DoesNotContain(store.Trackers, item => item.Id == Guid.Empty);
    }

    [Fact]
    public void CreateTracker_ShouldInsertAlphabeticallyAndRefreshPinnedCollection()
    {
        using DesktopTestHost host = new();
        host.CreateTracker("Bravo", ("Notes", FieldType.Text));
        host.CreateTracker("Zulu", ("Notes", FieldType.Text));
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });

        TrackerItemViewModel created = store.CreateTracker(
            "Alpha",
            "🧭",
            "Description",
            [new FieldDefinition("Done", FieldType.Checkbox, 0)]);

        Assert.Equal(new[] { "Alpha", "Bravo", "Zulu" }, store.Trackers.Select(item => item.Name));
        Assert.Equal("🧭", created.Icon);
        Assert.Equal("Description", created.Description);
        Assert.Empty(created.Entries);
        Assert.Empty(store.PinnedTrackers);
    }

    [Fact]
    public void UpdateTrackerDetails_ShouldRefreshAndResortTracker()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel first = store.CreateTracker("Alpha", "✨", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);
        store.CreateTracker("Charlie", "✨", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);

        store.UpdateTrackerDetails(first, "Zulu", "⭐", " updated ");

        Assert.Equal(new[] { "Charlie", "Zulu" }, store.Trackers.Select(item => item.Name));
        Assert.Equal("⭐", first.Icon);
        Assert.Equal("updated", first.Description);
        Assert.Throws<ArgumentNullException>(() => store.UpdateTrackerDetails(null!, "x", "x", "x"));
    }

    [Fact]
    public void ArchiveAndRestore_ShouldUpdateCommandsAndPinnedVisibility()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker("Journal", "📓", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);
        item.TogglePinCommand.Execute(null);

        Assert.True(item.IsPinned);
        Assert.Single(store.PinnedTrackers);

        store.ArchiveTracker(item);

        Assert.True(item.IsArchived);
        Assert.False(item.CanLogEntry);
        Assert.False(item.CanPin);
        Assert.True(item.RestoreCommand.CanExecute(null));
        Assert.Empty(store.PinnedTrackers);

        store.RestoreTracker(item);

        Assert.False(item.IsArchived);
        Assert.True(item.CanLogEntry);
        Assert.True(item.CanPin);
        Assert.Single(store.PinnedTrackers);

        Assert.Throws<ArgumentNullException>(() => store.ArchiveTracker(null!));
        Assert.Throws<ArgumentNullException>(() => store.RestoreTracker(null!));
    }

    [Fact]
    public void TogglePinCommand_ShouldPersistPinAndIgnoreArchivedTrackers()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker("Pinned", "📌", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);

        item.TogglePinCommand.Execute(null);
        Assert.True(host.Services.Preferences.IsTrackerPinned(item.Id));
        Assert.Equal("Unpin", item.PinButtonText);
        Assert.Single(store.PinnedTrackers);

        item.TogglePinCommand.Execute(null);
        Assert.False(host.Services.Preferences.IsTrackerPinned(item.Id));
        Assert.Equal("Pin", item.PinButtonText);
        Assert.Empty(store.PinnedTrackers);

        store.ArchiveTracker(item);
        item.TogglePinCommand.Execute(null);
        Assert.False(item.IsPinned);
        Assert.Empty(store.PinnedTrackers);
    }

    [Fact]
    public void EntryOperations_ShouldAddUpdateAndDeleteEntriesAndRefreshHistory()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker(
            "Practice",
            "🎵",
            string.Empty,
            [new FieldDefinition("Duration", FieldType.Duration, 0), new FieldDefinition("Notes", FieldType.Text, 1)]);
        Guid durationId = item.Fields[0].Id;
        Guid notesId = item.Fields[1].Id;
        DateTimeOffset firstDate = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

        store.AddEntry(item, firstDate, new Dictionary<Guid, object> { [durationId] = 20, [notesId] = "first" });

        EntryItemViewModel entry = Assert.Single(item.Entries);
        Assert.Equal("Duration: 20 min  •  Notes: first", entry.Summary);

        DateTimeOffset updatedDate = firstDate.AddDays(1);
        store.UpdateEntry(item, entry, updatedDate, new Dictionary<Guid, object?> { [durationId] = 0, [notesId] = "updated" });

        EntryItemViewModel updated = Assert.Single(item.Entries);
        Assert.Equal(entry.Id, updated.Id);
        Assert.Equal(updatedDate, updated.Date);
        Assert.Equal("Duration: 0 min  •  Notes: updated", updated.Summary);

        store.DeleteEntry(item, updated);
        Assert.Empty(item.Entries);

        Assert.Throws<ArgumentNullException>(() => store.AddEntry(null!, firstDate, new Dictionary<Guid, object>()));
        Assert.Throws<ArgumentNullException>(() => store.AddEntry(item, firstDate, null!));
        Assert.Throws<ArgumentNullException>(() => store.UpdateEntry(null!, updated, firstDate, new Dictionary<Guid, object?>()));
        Assert.Throws<ArgumentNullException>(() => store.UpdateEntry(item, null!, firstDate, new Dictionary<Guid, object?>()));
        Assert.Throws<ArgumentNullException>(() => store.UpdateEntry(item, updated, firstDate, null!));
        Assert.Throws<ArgumentNullException>(() => store.DeleteEntry(null!, updated));
        Assert.Throws<ArgumentNullException>(() => store.DeleteEntry(item, null!));
    }

    [Fact]
    public void DeleteTracker_ShouldRemoveTrackerAndClearItsPin()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker("To delete", "🗑️", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);
        item.TogglePinCommand.Execute(null);

        store.DeleteTracker(item);

        Assert.Empty(store.Trackers);
        Assert.Empty(store.PinnedTrackers);
        Assert.False(host.Services.Preferences.IsTrackerPinned(item.Id));
        Assert.Null(host.Services.GetAllTrackers.Execute().SingleOrDefault());
        Assert.Throws<ArgumentNullException>(() => store.DeleteTracker(null!));
    }
    [Fact]
    public void Reload_ShouldKeepLoadingWhenStalePreferenceCleanupCannotWrite()
    {
        using DesktopTestHost host = new();
        Guid staleId = Guid.NewGuid();
        host.Services.Preferences.SetTrackerPinned(staleId, true);
        host.CreateTracker("Still available", ("Notes", FieldType.Text));
        host.BlockPreferencesDirectory();

        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });

        Assert.Single(store.Trackers);
        Assert.Empty(store.PinnedTrackers);
        Assert.True(host.Services.Preferences.IsTrackerPinned(staleId));
    }

    [Fact]
    public void DeleteTracker_ShouldCompleteWhenClearingPersistedPinCannotWrite()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker(
            "Delete despite preferences failure",
            "🗑️",
            string.Empty,
            [new FieldDefinition("Notes", FieldType.Text, 0)]);
        item.TogglePinCommand.Execute(null);
        host.BlockPreferencesDirectory();

        store.DeleteTracker(item);

        Assert.Empty(store.Trackers);
        Assert.Empty(store.PinnedTrackers);
        Assert.Null(host.Services.GetAllTrackers.Execute().SingleOrDefault());
        Assert.True(host.Services.Preferences.IsTrackerPinned(item.Id));
    }

}
