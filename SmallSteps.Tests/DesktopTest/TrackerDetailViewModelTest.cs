
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.Collections.Generic;
using System.Linq;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Trackers;

public sealed class TrackerDetailViewModelTest
{
    [Fact]
    public void Constructor_ShouldRejectNullDependenciesAndInitializeActiveTrackerForm()
    {
        using DesktopTestHost host = new();
        TrackerItemViewModel item = new TrackerStore(host.Services, (_, _) => { }).CreateTracker(
            "Details",
            "📘",
            "Description",
            [
                new FieldDefinition("Done", FieldType.Checkbox, 0),
                new FieldDefinition("Minutes", FieldType.Duration, 1),
                new FieldDefinition("Notes", FieldType.Text, 2)
            ]);

        Assert.Throws<ArgumentNullException>(() => new TrackerDetailViewModel(null!, new TrackerStore(host.Services, (_, _) => { }), () => { }));
        Assert.Throws<ArgumentNullException>(() => new TrackerDetailViewModel(item, null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new TrackerDetailViewModel(item, new TrackerStore(host.Services, (_, _) => { }), null!));

        TrackerDetailViewModel viewModel = new(item, new TrackerStore(host.Services, (_, _) => { }), () => { });
        Assert.Same(item, viewModel.Tracker);
        Assert.Equal(3, viewModel.EntryFields.Count);
        Assert.True(viewModel.CanEditEntries);
        Assert.False(viewModel.IsArchived);
        Assert.True(viewModel.IsActiveNoticeVisible);
        Assert.False(viewModel.IsArchiveNoticeVisible);
        Assert.Equal("Add New Entry", viewModel.EntryFormTitle);
        Assert.Equal("Add Entry", viewModel.SaveEntryLabel);
        Assert.True(viewModel.SaveEntryCommand.CanExecute(null));
        Assert.False(viewModel.HasEntryError);
        Assert.False(viewModel.HasSettingsError);
    }

    [Fact]
    public void SaveEntry_ShouldValidateDurationAndPersistTypedAnswers()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker(
            "Practice",
            "🎵",
            string.Empty,
            [
                new FieldDefinition("Completed", FieldType.Checkbox, 0),
                new FieldDefinition("Duration", FieldType.Duration, 1),
                new FieldDefinition("Notes", FieldType.Text, 2)
            ]);
        TrackerDetailViewModel viewModel = new(item, store, () => { });
        viewModel.BeginNewEntry();

        viewModel.EntryFields[0].BooleanValue = true;
        viewModel.EntryFields[1].TextValue = "-2";
        viewModel.EntryFields[2].TextValue = "notes";
        viewModel.SaveEntryCommand.Execute(null);

        Assert.True(viewModel.HasEntryError);
        Assert.Contains("whole number", viewModel.EntryErrorMessage);
        Assert.Empty(item.Entries);

        viewModel.EntryFields[1].TextValue = "not a number";
        viewModel.SaveEntryCommand.Execute(null);
        Assert.Contains("whole number", viewModel.EntryErrorMessage);
        Assert.Empty(item.Entries);

        viewModel.EntryFields[1].TextValue = "0";
        viewModel.SaveEntryCommand.Execute(null);

        var entry = Assert.Single(item.Entries);
        Assert.False(viewModel.HasEntryError);
        Assert.False(viewModel.IsEditingEntry);
        Assert.Equal("Add New Entry", viewModel.EntryFormTitle);
        Assert.Equal("Completed: Yes  •  Duration: 0 min  •  Notes: notes", entry.Summary);
        Assert.True(viewModel.EntryFields[0].BooleanValue == false);
        Assert.Equal(string.Empty, viewModel.EntryFields[1].TextValue);
        Assert.Equal(string.Empty, viewModel.EntryFields[2].TextValue);
    }

    [Fact]
    public void EditAndCancelEntry_ShouldLoadExistingValuesAndApplyUpdates()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker(
            "Editing",
            "✏️",
            string.Empty,
            [new FieldDefinition("Minutes", FieldType.Duration, 0), new FieldDefinition("Notes", FieldType.Text, 1)]);
        Guid durationId = item.Fields[0].Id;
        Guid notesId = item.Fields[1].Id;
        store.AddEntry(item, DateTimeOffset.UtcNow, new Dictionary<Guid, object>
        {
            [durationId] = 30,
            [notesId] = "original"
        });

        TrackerDetailViewModel viewModel = new(item, store, () => { });
        EntryItemViewModel entry = Assert.Single(item.Entries);
        entry.EditCommand.Execute(null);

        Assert.True(viewModel.IsEditingEntry);
        Assert.Equal("Edit Entry", viewModel.EntryFormTitle);
        Assert.Equal("Save Changes", viewModel.SaveEntryLabel);
        Assert.Equal("30", viewModel.EntryFields[0].TextValue);
        Assert.Equal("original", viewModel.EntryFields[1].TextValue);

        viewModel.EntryFields[0].TextValue = "45";
        viewModel.EntryFields[1].TextValue = "changed";
        viewModel.SaveEntryCommand.Execute(null);

        EntryItemViewModel updated = Assert.Single(item.Entries);
        Assert.Equal("Minutes: 45 min  •  Notes: changed", updated.Summary);
        Assert.False(viewModel.IsEditingEntry);

        updated.EditCommand.Execute(null);
        Assert.True(viewModel.IsEditingEntry);
        viewModel.CancelEntryCommand.Execute(null);
        Assert.False(viewModel.IsEditingEntry);

        updated.EditCommand.Execute(null);
        updated.DeleteCommand.Execute(null);
        viewModel.ConfirmDeleteCommand.Execute(null);
        Assert.False(viewModel.IsEditingEntry);
        Assert.Empty(item.Entries);
        Assert.Empty(viewModel.EntryErrorMessage);
    }

    [Fact]
    public void EntryDeleteCommands_ShouldConfirmCancelAndHandleAlreadyDeletedEntry()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker("Delete entries", "🧹", string.Empty,
            [new FieldDefinition("Notes", FieldType.Text, 0)]);
        store.AddEntry(item, DateTimeOffset.UtcNow, new Dictionary<Guid, object> { [item.Fields[0].Id] = "Keep" });
        TrackerDetailViewModel viewModel = new(item, store, () => { });
        EntryItemViewModel entry = Assert.Single(item.Entries);

        entry.DeleteCommand.Execute(null);
        Assert.True(viewModel.IsDeleteConfirmationVisible);
        Assert.Same(entry, viewModel.PendingDeleteEntry);
        Assert.Contains("Delete the entry", viewModel.DeleteConfirmationText);
        viewModel.CancelDeleteCommand.Execute(null);
        Assert.False(viewModel.IsDeleteConfirmationVisible);
        Assert.Null(viewModel.PendingDeleteEntry);

        entry.DeleteCommand.Execute(null);
        viewModel.ConfirmDeleteCommand.Execute(null);
        Assert.Empty(item.Entries);
        Assert.False(viewModel.IsDeleteConfirmationVisible);

        store.AddEntry(item, DateTimeOffset.UtcNow, new Dictionary<Guid, object> { [item.Fields[0].Id] = "Gone" });
        EntryItemViewModel stale = Assert.Single(item.Entries);
        host.Services.DeleteEntry.Execute(item.Id, stale.Id);
        stale.DeleteCommand.Execute(null);
        viewModel.ConfirmDeleteCommand.Execute(null);
        Assert.True(viewModel.HasEntryError);
        Assert.Contains("not found", viewModel.EntryErrorMessage);
    }

    [Fact]
    public void TrackerSettingsAndLifecycleCommands_ShouldSaveArchiveRestoreDeleteAndNavigateBack()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker("Lifecycle", "📘", "Initial", [new FieldDefinition("Notes", FieldType.Text, 0)]);
        int backCalls = 0;
        TrackerDetailViewModel viewModel = new(item, store, () => backCalls++);

        viewModel.OpenTrackerSettingsCommand.Execute(null);
        Assert.True(viewModel.IsTrackerSettingsVisible);
        Assert.Equal("Lifecycle", viewModel.TrackerNameDraft);
        Assert.Equal("📘", viewModel.TrackerIconDraft);
        Assert.Equal("Initial", viewModel.TrackerDescriptionDraft);
        Assert.False(viewModel.IsArchiveNoticeVisible);

        viewModel.TrackerNameDraft = "   ";
        viewModel.SaveTrackerSettingsCommand.Execute(null);
        Assert.True(viewModel.HasSettingsError);
        Assert.True(viewModel.IsTrackerSettingsVisible);

        viewModel.TrackerNameDraft = " Updated ";
        viewModel.TrackerIconDraft = "⭐";
        viewModel.TrackerDescriptionDraft = " Changed ";
        viewModel.SaveTrackerSettingsCommand.Execute(null);
        Assert.False(viewModel.HasSettingsError);
        Assert.False(viewModel.IsTrackerSettingsVisible);
        Assert.Equal("Updated", item.Name);
        Assert.Equal("⭐", item.Icon);
        Assert.Equal("Changed", item.Description);

        viewModel.ArchiveTrackerCommand.Execute(null);
        Assert.True(viewModel.IsArchived);
        Assert.False(viewModel.CanEditEntries);
        Assert.True(viewModel.IsArchiveNoticeVisible);
        Assert.False(viewModel.IsActiveNoticeVisible);
        Assert.False(viewModel.SaveEntryCommand.CanExecute(null));
        Assert.True(viewModel.RestoreTrackerCommand.CanExecute(null));

        viewModel.BeginNewEntry();
        Assert.Single(viewModel.EntryFields);

        viewModel.RestoreTrackerCommand.Execute(null);
        Assert.False(viewModel.IsArchived);
        Assert.True(viewModel.CanEditEntries);
        Assert.True(viewModel.IsActiveNoticeVisible);

        viewModel.DeleteTrackerCommand.Execute(null);
        Assert.True(viewModel.IsDeleteTrackerConfirmationVisible);
        Assert.False(viewModel.IsDeleteTrackerButtonVisible);
        viewModel.CancelDeleteTrackerCommand.Execute(null);
        Assert.False(viewModel.IsDeleteTrackerConfirmationVisible);

        viewModel.DeleteTrackerCommand.Execute(null);
        viewModel.ConfirmDeleteTrackerCommand.Execute(null);
        Assert.Equal(1, backCalls);
        Assert.Empty(store.Trackers);

        viewModel.BackCommand.Execute(null);
        Assert.Equal(2, backCalls);
        viewModel.Dispose();
    }

    [Fact]
    public void TrackerDetail_ShouldShowErrorsWhenTrackerCannotBeSavedOrDeleted()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker("Missing", "✨", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);
        int backCalls = 0;
        TrackerDetailViewModel viewModel = new(item, store, () => backCalls++);

        host.Services.DeleteTracker.Execute(item.Id);
        viewModel.BeginNewEntry();
        viewModel.SaveEntryCommand.Execute(null);
        Assert.True(viewModel.HasEntryError);

        viewModel.OpenTrackerSettingsCommand.Execute(null);
        viewModel.TrackerNameDraft = "Renamed";
        viewModel.SaveTrackerSettingsCommand.Execute(null);
        Assert.True(viewModel.HasSettingsError);
        Assert.True(viewModel.IsTrackerSettingsVisible);
        viewModel.CancelTrackerSettingsCommand.Execute(null);
        Assert.False(viewModel.IsTrackerSettingsVisible);

        viewModel.DeleteTrackerCommand.Execute(null);
        viewModel.ConfirmDeleteTrackerCommand.Execute(null);
        Assert.True(viewModel.HasSettingsError);
        Assert.Equal(0, backCalls);

        viewModel.EntryErrorMessage = string.Empty;
        Assert.False(viewModel.HasEntryError);
        viewModel.SettingsErrorMessage = string.Empty;
        Assert.False(viewModel.HasSettingsError);
        viewModel.Dispose();
    }
    [Fact]
    public void TrackerDetail_ShouldRebuildEntryInputsWhenFieldsChangeAndIgnoreArchivedActions()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker(
            "Changing fields", "🧩", string.Empty, [new FieldDefinition("Notes", FieldType.Text, 0)]);
        TrackerDetailViewModel viewModel = new(item, store, () => { });

        Tracker model = host.Services.GetAllTrackers.Execute().Single();
        model.AddField(new FieldDefinition("Completed", FieldType.Checkbox, 1));
        new SmallSteps.Infrastructure.Persistence.SqliteTrackerRepository(
            new SmallSteps.Infrastructure.Persistence.SqliteConnectionFactory(host.Services.DatabasePath)).Update(model);
        store.Reload();

        Assert.Equal(2, viewModel.EntryFields.Count);
        Assert.Equal(new[] { "Notes", "Completed" }, viewModel.EntryFields.Select(field => field.Name));

        store.AddEntry(item, DateTimeOffset.UtcNow, new Dictionary<Guid, object>
        {
            [item.Fields[0].Id] = "keep this entry"
        });
        EntryItemViewModel existing = Assert.Single(item.Entries);

        store.ArchiveTracker(item);
        existing.EditCommand.Execute(null);
        existing.DeleteCommand.Execute(null);
        Assert.False(viewModel.IsEditingEntry);
        Assert.Null(viewModel.PendingDeleteEntry);

        viewModel.BeginNewEntry();
        viewModel.SaveEntryCommand.Execute(null);

        EntryItemViewModel retained = Assert.Single(item.Entries);
        Assert.Equal(existing.Id, retained.Id);
        Assert.Equal("Notes: keep this entry", retained.Summary);
        viewModel.Dispose();
    }

    [Fact]
    public void SaveEntry_ShouldAllowBlankOptionalFieldsAndIgnoreDeleteWithoutPendingEntry()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel item = store.CreateTracker(
            "Optional values",
            "📝",
            string.Empty,
            [
                new FieldDefinition("Completed", FieldType.Checkbox, 0),
                new FieldDefinition("Duration", FieldType.Duration, 1),
                new FieldDefinition("Notes", FieldType.Text, 2)
            ]);
        TrackerDetailViewModel viewModel = new(item, store, () => { });

        viewModel.ConfirmDeleteCommand.Execute(null);
        Assert.Null(viewModel.PendingDeleteEntry);

        viewModel.EntryFields[0].BooleanValue = false;
        viewModel.EntryFields[1].TextValue = "   ";
        viewModel.EntryFields[2].TextValue = "   ";
        viewModel.SaveEntryCommand.Execute(null);

        EntryItemViewModel entry = Assert.Single(item.Entries);
        Assert.Equal("Completed: No", entry.Summary);
        Assert.Single(entry.Values);
        Assert.Equal(false, entry.Values[item.Fields[0].Id]);
        Assert.False(viewModel.HasEntryError);
    }

}