// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using SmallSteps.Desktop.Services;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Responses;
using SmallSteps.Domain.Trackers;

/// <summary>
/// Coordinates tracker and entry operations through the Application use cases.
/// </summary>
public sealed class TrackerStore
{
    private readonly DesktopServices _services;
    private readonly Action<TrackerItemViewModel, bool> _openTracker;

    public TrackerStore(
        DesktopServices services,
        Action<TrackerItemViewModel, bool> openTracker)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _openTracker = openTracker ?? throw new ArgumentNullException(nameof(openTracker));

        Trackers = new ObservableCollection<TrackerItemViewModel>();
        PinnedTrackers = new ObservableCollection<TrackerItemViewModel>();
        Reload();
    }

    public ObservableCollection<TrackerItemViewModel> Trackers { get; }
    public ObservableCollection<TrackerItemViewModel> PinnedTrackers { get; }

    public void Reload()
    {
        Dictionary<Guid, TrackerItemViewModel> existingItems =
            Trackers.ToDictionary(item => item.Id);

        List<TrackerItemViewModel> refreshedItems = [];

        foreach (Tracker tracker in _services.GetAllTrackers.Execute())
        {
            IReadOnlyList<Entry> history = _services.GetTrackerHistory.Execute(tracker.Id);

            if (existingItems.TryGetValue(tracker.Id, out TrackerItemViewModel? existingItem))
            {
                existingItem.Update(tracker, history);
                existingItem.SetPinned(_services.Preferences.IsTrackerPinned(tracker.Id));
                refreshedItems.Add(existingItem);
            }
            else
            {
                refreshedItems.Add(new TrackerItemViewModel(
                    tracker,
                    history,
                    _openTracker,
                    RestoreTracker,
                    TogglePin,
                    _services.Preferences.IsTrackerPinned(tracker.Id)));
            }
        }

        Trackers.Clear();

        foreach (TrackerItemViewModel item in refreshedItems)
        {
            Trackers.Add(item);
        }

        try
        {
            _services.Preferences.RemovePinnedTrackersExcept(refreshedItems.Select(item => item.Id));
        }
        catch (IOException)
        {
            // Stale IDs are ignored by the visible pinned list. A later settings write can prune them.
        }
        catch (UnauthorizedAccessException)
        {
            // A read-only preferences file must not prevent tracker history from loading.
        }

        RefreshPinnedTrackers();
    }

    public TrackerItemViewModel CreateTracker(
        string name,
        string icon,
        string description,
        IReadOnlyList<FieldDefinition> fields)
    {
        Tracker tracker = _services.CreateTracker.Execute(name, icon, description, fields);
        IReadOnlyList<Entry> history = _services.GetTrackerHistory.Execute(tracker.Id);

        TrackerItemViewModel item = new(
            tracker,
            history,
            _openTracker,
            RestoreTracker,
            TogglePin,
            isPinned: false);

        int index = 0;
        while (index < Trackers.Count
            && string.Compare(Trackers[index].Name, item.Name, StringComparison.OrdinalIgnoreCase) < 0)
        {
            index++;
        }

        Trackers.Insert(index, item);
        RefreshPinnedTrackers();
        return item;
    }

    public void UpdateTrackerDetails(
        TrackerItemViewModel tracker,
        string name,
        string icon,
        string description)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        _services.UpdateTrackerDetails.Execute(tracker.Id, name, icon, description);
        RefreshTracker(tracker);
    }

    public void ArchiveTracker(TrackerItemViewModel tracker)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        _services.ArchiveTracker.Execute(tracker.Id);
        RefreshTracker(tracker);
    }

    public void RestoreTracker(TrackerItemViewModel tracker)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        _services.RestoreTracker.Execute(tracker.Id);
        RefreshTracker(tracker);
    }

    public void DeleteTracker(TrackerItemViewModel tracker)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        Guid deletedTrackerId = tracker.Id;
        _services.DeleteTracker.Execute(deletedTrackerId);
        Trackers.Remove(tracker);

        try
        {
            _services.Preferences.SetTrackerPinned(deletedTrackerId, isPinned: false);
        }
        catch (IOException)
        {
            // The tracker is already deleted. A stale preference is hidden and pruned on a later reload.
        }
        catch (UnauthorizedAccessException)
        {
            // A read-only preferences file must not make a successful database deletion look unsuccessful.
        }

        RefreshPinnedTrackers();
    }

    public void AddEntry(
        TrackerItemViewModel tracker,
        DateTimeOffset date,
        IReadOnlyDictionary<Guid, object> answers)
    {
        ArgumentNullException.ThrowIfNull(tracker);
        ArgumentNullException.ThrowIfNull(answers);

        _services.AddEntry.Execute(tracker.Id, date, answers);
        RefreshTracker(tracker);
    }

    public void UpdateEntry(
        TrackerItemViewModel tracker,
        EntryItemViewModel entry,
        DateTimeOffset date,
        IReadOnlyDictionary<Guid, object?> answers)
    {
        ArgumentNullException.ThrowIfNull(tracker);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(answers);

        _services.UpdateEntry.Execute(tracker.Id, entry.Id, date, answers);
        RefreshTracker(tracker);
    }

    public void DeleteEntry(TrackerItemViewModel tracker, EntryItemViewModel entry)
    {
        ArgumentNullException.ThrowIfNull(tracker);
        ArgumentNullException.ThrowIfNull(entry);

        _services.DeleteEntry.Execute(tracker.Id, entry.Id);
        RefreshTracker(tracker);
    }

    private void RefreshTracker(TrackerItemViewModel item)
    {
        Tracker? tracker = _services.GetAllTrackers.Execute()
            .FirstOrDefault(candidate => candidate.Id == item.Id);

        if (tracker is null)
        {
            Trackers.Remove(item);
            RefreshPinnedTrackers();
            return;
        }

        IReadOnlyList<Entry> history = _services.GetTrackerHistory.Execute(tracker.Id);
        item.Update(tracker, history);
        SortTrackerItem(item);
        RefreshPinnedTrackers();
    }

    private void TogglePin(TrackerItemViewModel tracker)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        if (tracker.IsArchived)
        {
            return;
        }

        bool nextState = !tracker.IsPinned;
        _services.Preferences.SetTrackerPinned(tracker.Id, nextState);
        tracker.SetPinned(nextState);
        RefreshPinnedTrackers();
    }

    private void RefreshPinnedTrackers()
    {
        PinnedTrackers.Clear();

        foreach (TrackerItemViewModel tracker in Trackers
                     .Where(item => item.IsPinned && !item.IsArchived)
                     .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            PinnedTrackers.Add(tracker);
        }
    }

    private void SortTrackerItem(TrackerItemViewModel item)
    {
        int currentIndex = Trackers.IndexOf(item);

        if (currentIndex < 0)
        {
            return;
        }

        Trackers.RemoveAt(currentIndex);

        int targetIndex = 0;
        while (targetIndex < Trackers.Count
            && string.Compare(Trackers[targetIndex].Name, item.Name, StringComparison.OrdinalIgnoreCase) < 0)
        {
            targetIndex++;
        }

        Trackers.Insert(targetIndex, item);
    }
}

/// <summary>
/// Presentation wrapper around a persisted Domain tracker.
/// </summary>
public sealed class TrackerItemViewModel : ViewModelBase
{
    private Tracker _model;
    private readonly Action<TrackerItemViewModel, bool> _openTracker;
    private readonly Action<TrackerItemViewModel> _restoreTracker;
    private readonly Action<TrackerItemViewModel> _togglePin;
    private bool _isPinned;

    public TrackerItemViewModel(
        Tracker model,
        IReadOnlyList<Entry> entries,
        Action<TrackerItemViewModel, bool> openTracker,
        Action<TrackerItemViewModel> restoreTracker,
        Action<TrackerItemViewModel> togglePin,
        bool isPinned)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        ArgumentNullException.ThrowIfNull(entries);
        _openTracker = openTracker ?? throw new ArgumentNullException(nameof(openTracker));
        _restoreTracker = restoreTracker ?? throw new ArgumentNullException(nameof(restoreTracker));
        _togglePin = togglePin ?? throw new ArgumentNullException(nameof(togglePin));
        _isPinned = isPinned;

        Entries = new ObservableCollection<EntryItemViewModel>();
        Entries.CollectionChanged += OnEntriesChanged;

        OpenCommand = new RelayCommand(() => _openTracker(this, false));
        LogEntryCommand = new RelayCommand(() => _openTracker(this, true), () => CanLogEntry);
        RestoreCommand = new RelayCommand(() => _restoreTracker(this), () => IsArchived);
        TogglePinCommand = new RelayCommand(() => _togglePin(this), () => CanPin);

        Update(model, entries);
    }

    public Guid Id => _model.Id;
    public string Name => _model.Name;
    public string Icon => _model.Icon;
    public string Description => _model.Description;
    public bool IsArchived => _model.IsArchived;
    public bool CanLogEntry => !IsArchived;
    public bool IsPinned => _isPinned;
    public bool CanPin => !IsArchived;
    public string PinButtonText => IsPinned ? "Unpin" : "Pin";
    public IReadOnlyList<FieldDefinition> Fields => _model.Fields;

    public ObservableCollection<EntryItemViewModel> Entries { get; }

    public RelayCommand OpenCommand { get; }
    public RelayCommand LogEntryCommand { get; }
    public RelayCommand RestoreCommand { get; }
    public RelayCommand TogglePinCommand { get; }

    public string EntryCountLabel => Entries.Count == 1
        ? "1 entry"
        : $"{Entries.Count} entries";

    public bool HasNoEntries => Entries.Count == 0;

    public string LastUpdatedLabel => Entries.Count == 0
        ? "No entries yet"
        : $"Last entry: {Entries[0].Date.ToLocalTime():MMM d, h:mm tt}";

    public void Update(Tracker model, IReadOnlyList<Entry> entries)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(entries);

        bool fieldsChanged = !HaveSameFields(_model.Fields, model.Fields);
        _model = model;

        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(IsArchived));
        OnPropertyChanged(nameof(CanLogEntry));
        OnPropertyChanged(nameof(CanPin));

        if (fieldsChanged)
        {
            OnPropertyChanged(nameof(Fields));
        }

        LogEntryCommand.NotifyCanExecuteChanged();
        RestoreCommand.NotifyCanExecuteChanged();
        TogglePinCommand.NotifyCanExecuteChanged();

        Entries.Clear();

        foreach (Entry entry in entries)
        {
            Entries.Add(new EntryItemViewModel(model, entry));
        }
    }

    public void SetPinned(bool isPinned)
    {
        if (_isPinned == isPinned)
        {
            return;
        }

        _isPinned = isPinned;
        OnPropertyChanged(nameof(IsPinned));
        OnPropertyChanged(nameof(PinButtonText));
    }

    private static bool HaveSameFields(
        IReadOnlyList<FieldDefinition> first,
        IReadOnlyList<FieldDefinition> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (int index = 0; index < first.Count; index++)
        {
            FieldDefinition left = first[index];
            FieldDefinition right = second[index];

            if (left.Id != right.Id
                || left.Name != right.Name
                || left.Type != right.Type
                || left.DisplayOrder != right.DisplayOrder)
            {
                return false;
            }
        }

        return true;
    }

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(EntryCountLabel));
        OnPropertyChanged(nameof(HasNoEntries));
        OnPropertyChanged(nameof(LastUpdatedLabel));
    }
}

/// <summary>
/// Presentation wrapper around a persisted Domain entry.
/// </summary>
public sealed class EntryItemViewModel : ViewModelBase
{
    private readonly Tracker _tracker;
    private readonly Entry _model;
    private Action<EntryItemViewModel>? _editAction;
    private Action<EntryItemViewModel>? _deleteAction;
    private Func<bool>? _canEdit;

    public EntryItemViewModel(Tracker tracker, Entry model)
    {
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _model = model ?? throw new ArgumentNullException(nameof(model));

        EditCommand = new RelayCommand(() => _editAction?.Invoke(this), () => _canEdit?.Invoke() ?? false);
        DeleteCommand = new RelayCommand(() => _deleteAction?.Invoke(this), () => _canEdit?.Invoke() ?? false);
    }

    public Guid Id => _model.Id;
    public DateTimeOffset Date => _model.Date;
    public string TrackerName => _tracker.Name;

    public string DateLabel => Date.ToLocalTime()
        .ToString("MMMM d, yyyy 'at' h:mm tt", CultureInfo.CurrentCulture);

    public IReadOnlyDictionary<Guid, object> Values
    {
        get
        {
            Dictionary<Guid, object> values = [];

            foreach (Response response in _model.Responses)
            {
                if (response.TryGetValue(out object? value) && value is not null)
                {
                    values[response.FieldDefinitionId] = value;
                }
            }

            return values;
        }
    }

    public string Summary
    {
        get
        {
            List<string> parts = [];

            foreach (FieldDefinition definition in _tracker.Fields)
            {
                Response? response = _model.Responses.FirstOrDefault(
                    item => item.FieldDefinitionId == definition.Id);

                if (response is null || !response.TryGetValue(out object? value) || value is null)
                {
                    continue;
                }

                string displayValue = definition.Type switch
                {
                    FieldType.Checkbox => (bool)value ? "Yes" : "No",
                    FieldType.Duration => $"{value} min",
                    FieldType.Text => value.ToString() ?? string.Empty,
                    _ => value.ToString() ?? string.Empty
                };

                if (definition.Type == FieldType.Text && string.IsNullOrWhiteSpace(displayValue))
                {
                    continue;
                }

                parts.Add($"{definition.Name}: {displayValue}");
            }

            return parts.Count == 0
                ? "No fields were answered."
                : string.Join("  •  ", parts);
        }
    }

    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public void SetActions(
        Action<EntryItemViewModel> editAction,
        Action<EntryItemViewModel> deleteAction,
        Func<bool> canEdit)
    {
        _editAction = editAction ?? throw new ArgumentNullException(nameof(editAction));
        _deleteAction = deleteAction ?? throw new ArgumentNullException(nameof(deleteAction));
        _canEdit = canEdit ?? throw new ArgumentNullException(nameof(canEdit));

        EditCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }
}

public sealed class EntryFieldInputViewModel : ViewModelBase
{
    private string _textValue = string.Empty;
    private bool _booleanValue;

    public EntryFieldInputViewModel(FieldDefinition field)
    {
        ArgumentNullException.ThrowIfNull(field);

        FieldId = field.Id;
        Name = field.Name;
        Type = field.Type;
    }

    public Guid FieldId { get; }
    public string Name { get; }
    public FieldType Type { get; }
    public bool IsCheckbox => Type == FieldType.Checkbox;
    public bool IsDuration => Type == FieldType.Duration;
    public bool IsText => Type == FieldType.Text;
    public string InputLabel => IsDuration ? $"{Name} (minutes)" : Name;

    public string TextValue
    {
        get => _textValue;
        set => SetProperty(ref _textValue, value);
    }

    public bool BooleanValue
    {
        get => _booleanValue;
        set => SetProperty(ref _booleanValue, value);
    }

    public void SetValue(object value)
    {
        ArgumentNullException.ThrowIfNull(value);

        switch (Type)
        {
            case FieldType.Checkbox:
                BooleanValue = (bool)value;
                break;
            case FieldType.Duration:
                TextValue = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                break;
            case FieldType.Text:
                TextValue = value.ToString() ?? string.Empty;
                break;
        }
    }
}

public sealed class TrackerFieldDraftViewModel : ViewModelBase
{
    private string _name;
    private string _selectedType;
    private Action<TrackerFieldDraftViewModel>? _removeAction;

    public TrackerFieldDraftViewModel(string name = "New field", string selectedType = "Text")
    {
        _name = name;
        _selectedType = selectedType;
        RemoveCommand = new RelayCommand(() => _removeAction?.Invoke(this));
    }

    public IReadOnlyList<string> TypeOptions { get; } = ["Checkbox", "Duration", "Text"];
    public RelayCommand RemoveCommand { get; }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string SelectedType
    {
        get => _selectedType;
        set => SetProperty(ref _selectedType, value);
    }

    public void SetRemoveAction(Action<TrackerFieldDraftViewModel> removeAction)
    {
        _removeAction = removeAction ?? throw new ArgumentNullException(nameof(removeAction));
    }
}
