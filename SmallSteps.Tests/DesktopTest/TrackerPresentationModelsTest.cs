// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Responses;
using SmallSteps.Domain.Trackers;

public sealed class TrackerPresentationModelsTest
{
    [Fact]
    public void RelayCommand_ShouldExecuteAndRaiseCanExecuteChanged()
    {
        int executions = 0;
        bool canExecute = false;
        RelayCommand command = new(() => executions++, () => canExecute);
        int notifications = 0;
        command.CanExecuteChanged += (_, _) => notifications++;

        Assert.False(command.CanExecute(null));
        command.NotifyCanExecuteChanged();
        Assert.Equal(1, notifications);

        canExecute = true;
        Assert.True(command.CanExecute(null));
        command.Execute(null);
        Assert.Equal(1, executions);

        RelayCommand alwaysEnabled = new(() => executions++);
        Assert.True(alwaysEnabled.CanExecute(null));
        Assert.Throws<ArgumentNullException>(() => new RelayCommand(null!));
    }


    [Fact]
    public void TrackerItemViewModel_Constructor_ShouldRejectNullInputsAndCallbacks()
    {
        Tracker tracker = new("Constructor guards");
        Assert.Throws<ArgumentNullException>(() => new TrackerItemViewModel(
            null!, [], (_, _) => { }, _ => { }, _ => { }, false));
        Assert.Throws<ArgumentNullException>(() => new TrackerItemViewModel(
            tracker, null!, (_, _) => { }, _ => { }, _ => { }, false));
        Assert.Throws<ArgumentNullException>(() => new TrackerItemViewModel(
            tracker, [], null!, _ => { }, _ => { }, false));
        Assert.Throws<ArgumentNullException>(() => new TrackerItemViewModel(
            tracker, [], (_, _) => { }, null!, _ => { }, false));
        Assert.Throws<ArgumentNullException>(() => new TrackerItemViewModel(
            tracker, [], (_, _) => { }, _ => { }, null!, false));
    }

    [Fact]
    public void TrackerItemViewModel_ShouldExposePropertiesAndRefreshEntryDerivedState()
    {
        Tracker tracker = new("Journal", "📓", "Daily notes");
        FieldDefinition notes = new("Notes", FieldType.Text, 0);
        tracker.AddField(notes);
        List<string> changed = [];
        TrackerItemViewModel item = new(
            tracker,
            [],
            (_, _) => { },
            _ => { },
            _ => { },
            isPinned: false);
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName ?? string.Empty);

        Assert.Equal(tracker.Id, item.Id);
        Assert.Equal("Journal", item.Name);
        Assert.Equal("📓", item.Icon);
        Assert.Equal("Daily notes", item.Description);
        Assert.False(item.IsArchived);
        Assert.True(item.CanLogEntry);
        Assert.True(item.CanPin);
        Assert.Equal("Pin", item.PinButtonText);
        Assert.Equal("0 entries", item.EntryCountLabel);
        Assert.True(item.HasNoEntries);
        Assert.Equal("No entries yet", item.LastUpdatedLabel);

        item.SetPinned(true);
        Assert.True(item.IsPinned);
        Assert.Equal("Unpin", item.PinButtonText);
        Assert.Contains(nameof(TrackerItemViewModel.IsPinned), changed);

        item.SetPinned(true);
        Assert.Single(changed.FindAll(name => name == nameof(TrackerItemViewModel.IsPinned)));

        DateTimeOffset date = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        Entry entry = new(tracker.Id, date);
        Response response = new(entry, tracker, notes);
        response.SetValue("A journal entry");
        entry.AddResponse(response);

        item.Update(tracker, [entry]);
        Assert.Equal("1 entry", item.EntryCountLabel);
        Assert.False(item.HasNoEntries);
        Assert.StartsWith("Last entry: ", item.LastUpdatedLabel);
        Assert.Single(item.Entries);

        Tracker renamed = Tracker.Rehydrate(
            tracker.Id,
            "Renamed",
            "⭐",
            "New description",
            isArchived: true,
            [FieldDefinition.Rehydrate(notes.Id, "Journal notes", FieldType.Text, 0)]);
        item.Update(renamed, [entry]);

        Assert.Equal("Renamed", item.Name);
        Assert.Equal("⭐", item.Icon);
        Assert.Equal("New description", item.Description);
        Assert.True(item.IsArchived);
        Assert.False(item.CanLogEntry);
        Assert.False(item.CanPin);
        Assert.False(item.LogEntryCommand.CanExecute(null));
        Assert.True(item.RestoreCommand.CanExecute(null));
        Assert.False(item.TogglePinCommand.CanExecute(null));
        Assert.Contains(nameof(TrackerItemViewModel.Fields), changed);

        Assert.Throws<ArgumentNullException>(() => item.Update(null!, []));
        Assert.Throws<ArgumentNullException>(() => item.Update(renamed, null!));
    }

    [Fact]
    public void TrackerItemCommands_ShouldInvokeTheirCallbacks()
    {
        Tracker tracker = new("Commands");
        int opened = 0;
        bool startNew = false;
        int restored = 0;
        int pinToggles = 0;
        TrackerItemViewModel item = new(
            tracker,
            [],
            (_, createEntry) => { opened++; startNew = createEntry; },
            _ => restored++,
            _ => pinToggles++,
            false);

        item.OpenCommand.Execute(null);
        item.LogEntryCommand.Execute(null);
        item.RestoreCommand.Execute(null);
        item.TogglePinCommand.Execute(null);

        Assert.Equal(2, opened);
        Assert.True(startNew);
        Assert.Equal(1, restored);
        Assert.Equal(1, pinToggles);
    }

    [Fact]
    public void EntryItemViewModel_ShouldProjectValuesAndFormatSummaryForAllFieldTypes()
    {
        Tracker tracker = new("Mixed fields");
        FieldDefinition checkbox = new("Completed", FieldType.Checkbox, 0);
        FieldDefinition duration = new("Duration", FieldType.Duration, 1);
        FieldDefinition notes = new("Notes", FieldType.Text, 2);
        FieldDefinition blankText = new("Blank", FieldType.Text, 3);
        tracker.AddField(checkbox);
        tracker.AddField(duration);
        tracker.AddField(notes);
        tracker.AddField(blankText);

        Entry entry = new(tracker.Id, new DateTimeOffset(2026, 12, 16, 14, 30, 0, TimeSpan.Zero));
        Response checkboxResponse = new(entry, tracker, checkbox);
        checkboxResponse.SetValue(false);
        Response durationResponse = new(entry, tracker, duration);
        durationResponse.SetValue(0);
        Response notesResponse = new(entry, tracker, notes);
        notesResponse.SetValue("Practice");
        Response blankResponse = new(entry, tracker, blankText);
        blankResponse.SetValue("  ");
        entry.AddResponse(checkboxResponse);
        entry.AddResponse(durationResponse);
        entry.AddResponse(notesResponse);
        entry.AddResponse(blankResponse);

        EntryItemViewModel item = new(tracker, entry);
        Assert.Equal(entry.Id, item.Id);
        Assert.Equal(entry.Date, item.Date);
        Assert.Equal("Mixed fields", item.TrackerName);
        Assert.Contains("December 16, 2026", item.DateLabel);
        Assert.Equal(4, item.Values.Count);
        Assert.Equal(false, item.Values[checkbox.Id]);
        Assert.Equal(0, item.Values[duration.Id]);
        Assert.Equal("Practice", item.Values[notes.Id]);
        Assert.Equal("Completed: No  •  Duration: 0 min  •  Notes: Practice", item.Summary);

        Entry empty = new(tracker.Id, DateTimeOffset.UtcNow);
        EntryItemViewModel emptyItem = new(tracker, empty);
        Assert.Empty(emptyItem.Values);
        Assert.Equal("No fields were answered.", emptyItem.Summary);

        Assert.Throws<ArgumentNullException>(() => new EntryItemViewModel(null!, entry));
        Assert.Throws<ArgumentNullException>(() => new EntryItemViewModel(tracker, null!));
    }

    [Fact]
    public void EntryItemCommands_ShouldRespectCanEditAndInvokeConfiguredActions()
    {
        Tracker tracker = new("Entry commands");
        Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
        EntryItemViewModel item = new(tracker, entry);
        int edits = 0;
        int deletes = 0;
        bool canEdit = false;

        Assert.False(item.EditCommand.CanExecute(null));
        Assert.False(item.DeleteCommand.CanExecute(null));

        item.SetActions(_ => edits++, _ => deletes++, () => canEdit);
        Assert.False(item.EditCommand.CanExecute(null));
        canEdit = true;
        Assert.True(item.EditCommand.CanExecute(null));
        Assert.True(item.DeleteCommand.CanExecute(null));
        item.EditCommand.Execute(null);
        item.DeleteCommand.Execute(null);

        Assert.Equal(1, edits);
        Assert.Equal(1, deletes);
        Assert.Throws<ArgumentNullException>(() => item.SetActions(null!, _ => { }, () => true));
        Assert.Throws<ArgumentNullException>(() => item.SetActions(_ => { }, null!, () => true));
        Assert.Throws<ArgumentNullException>(() => item.SetActions(_ => { }, _ => { }, null!));
    }

    [Fact]
    public void EntryFieldInputViewModel_ShouldFormatAndSetValuesForEachSupportedType()
    {
        EntryFieldInputViewModel checkbox = new(new FieldDefinition("Done", FieldType.Checkbox, 0));
        EntryFieldInputViewModel duration = new(new FieldDefinition("Time", FieldType.Duration, 1));
        EntryFieldInputViewModel text = new(new FieldDefinition("Notes", FieldType.Text, 2));

        Assert.True(checkbox.IsCheckbox);
        Assert.False(checkbox.IsDuration);
        Assert.False(checkbox.IsText);
        Assert.Equal("Time (minutes)", duration.InputLabel);
        Assert.True(duration.IsDuration);
        Assert.True(text.IsText);

        checkbox.SetValue(true);
        duration.SetValue(45);
        text.SetValue("words");

        Assert.True(checkbox.BooleanValue);
        Assert.Equal("45", duration.TextValue);
        Assert.Equal("words", text.TextValue);

        checkbox.BooleanValue = false;
        duration.TextValue = "0";
        text.TextValue = string.Empty;
        Assert.False(checkbox.BooleanValue);
        Assert.Equal("0", duration.TextValue);
        Assert.Equal(string.Empty, text.TextValue);

        Assert.Throws<ArgumentNullException>(() => new EntryFieldInputViewModel(null!));
        Assert.Throws<ArgumentNullException>(() => checkbox.SetValue(null!));
        Assert.Throws<InvalidCastException>(() => checkbox.SetValue("true"));
    }

    [Fact]
    public void TrackerFieldDraftViewModel_ShouldUpdatePropertiesAndInvokeRemoveAction()
    {
        TrackerFieldDraftViewModel draft = new();
        int removeCalls = 0;
        Assert.Equal("New field", draft.Name);
        Assert.Equal("Text", draft.SelectedType);
        Assert.Equal(new[] { "Checkbox", "Duration", "Text" }, draft.TypeOptions);

        draft.Name = "Summary";
        draft.SelectedType = "Duration";
        draft.SetRemoveAction(removed =>
        {
            Assert.Same(draft, removed);
            removeCalls++;
        });
        draft.RemoveCommand.Execute(null);

        Assert.Equal("Summary", draft.Name);
        Assert.Equal("Duration", draft.SelectedType);
        Assert.Equal(1, removeCalls);
        Assert.Throws<ArgumentNullException>(() => draft.SetRemoveAction(null!));
    }
}
