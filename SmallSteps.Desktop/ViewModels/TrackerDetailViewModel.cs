// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using SmallSteps.Domain.Fields;

public sealed class TrackerDetailViewModel : ViewModelBase
{
    private readonly TrackerStore _store;
    private readonly Action _backAction;
    private bool _isTrackerSettingsVisible;
    private bool _isDeleteTrackerConfirmationVisible;
    private string _trackerNameDraft = string.Empty;
    private string _trackerIconDraft = string.Empty;
    private string _trackerDescriptionDraft = string.Empty;
    private bool _isEditingEntry;
    private EntryItemViewModel? _editingEntry;
    private EntryItemViewModel? _pendingDeleteEntry;
    private string _entryErrorMessage = string.Empty;
    private string _settingsErrorMessage = string.Empty;

    public TrackerDetailViewModel(
        TrackerItemViewModel tracker,
        TrackerStore store,
        Action backAction)
    {
        Tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _backAction = backAction ?? throw new ArgumentNullException(nameof(backAction));

        EntryFields = new ObservableCollection<EntryFieldInputViewModel>();

        SaveEntryCommand = new RelayCommand(SaveEntry, () => CanEditEntries);
        CancelEntryCommand = new RelayCommand(CancelEntry);
        OpenTrackerSettingsCommand = new RelayCommand(OpenTrackerSettings);
        SaveTrackerSettingsCommand = new RelayCommand(SaveTrackerSettings);
        CancelTrackerSettingsCommand = new RelayCommand(CancelTrackerSettings);
        DeleteTrackerCommand = new RelayCommand(() => IsDeleteTrackerConfirmationVisible = true);
        ConfirmDeleteTrackerCommand = new RelayCommand(ConfirmDeleteTracker);
        CancelDeleteTrackerCommand = new RelayCommand(() => IsDeleteTrackerConfirmationVisible = false);
        ArchiveTrackerCommand = new RelayCommand(
            () => _store.ArchiveTracker(Tracker),
            () => !Tracker.IsArchived);
        RestoreTrackerCommand = new RelayCommand(
            () => _store.RestoreTracker(Tracker),
            () => Tracker.IsArchived);
        BackCommand = new RelayCommand(_backAction);
        ConfirmDeleteCommand = new RelayCommand(ConfirmDelete);
        CancelDeleteCommand = new RelayCommand(() => PendingDeleteEntry = null);

        Tracker.PropertyChanged += OnTrackerPropertyChanged;
        Tracker.Entries.CollectionChanged += OnEntriesChanged;

        AttachEntryActions();
        BuildEntryFields();
    }

    public TrackerItemViewModel Tracker { get; }
    public ObservableCollection<EntryFieldInputViewModel> EntryFields { get; }

    public RelayCommand SaveEntryCommand { get; }
    public RelayCommand CancelEntryCommand { get; }
    public RelayCommand OpenTrackerSettingsCommand { get; }
    public RelayCommand SaveTrackerSettingsCommand { get; }
    public RelayCommand CancelTrackerSettingsCommand { get; }
    public RelayCommand DeleteTrackerCommand { get; }
    public RelayCommand ConfirmDeleteTrackerCommand { get; }
    public RelayCommand CancelDeleteTrackerCommand { get; }
    public RelayCommand ArchiveTrackerCommand { get; }
    public RelayCommand RestoreTrackerCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand ConfirmDeleteCommand { get; }
    public RelayCommand CancelDeleteCommand { get; }

    public bool CanEditEntries => !Tracker.IsArchived;
    public bool IsArchived => Tracker.IsArchived;
    public bool IsEditingEntry => _isEditingEntry;
    public bool IsDeleteTrackerButtonVisible => !IsDeleteTrackerConfirmationVisible;
    public string DeleteTrackerConfirmationText =>
        $"Permanently delete '{Tracker.Name}' and all its fields, entries, and responses? This cannot be undone.";
    public bool IsArchiveNoticeVisible => Tracker.IsArchived && !IsTrackerSettingsVisible;
    public bool IsActiveNoticeVisible => !Tracker.IsArchived;
    public string EntryFormTitle => _isEditingEntry ? "Edit Entry" : "Add New Entry";
    public string SaveEntryLabel => _isEditingEntry ? "Save Changes" : "Add Entry";

    public string EntryErrorMessage
    {
        get => _entryErrorMessage;
        set
        {
            if (SetProperty(ref _entryErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasEntryError));
            }
        }
    }

    public bool HasEntryError => !string.IsNullOrWhiteSpace(EntryErrorMessage);

    public bool IsTrackerSettingsVisible
    {
        get => _isTrackerSettingsVisible;
        set
        {
            if (SetProperty(ref _isTrackerSettingsVisible, value))
            {
                OnPropertyChanged(nameof(IsArchiveNoticeVisible));
            }
        }
    }

    public bool IsDeleteTrackerConfirmationVisible
    {
        get => _isDeleteTrackerConfirmationVisible;
        private set
        {
            if (SetProperty(ref _isDeleteTrackerConfirmationVisible, value))
            {
                OnPropertyChanged(nameof(IsDeleteTrackerButtonVisible));
            }
        }
    }

    public string TrackerNameDraft
    {
        get => _trackerNameDraft;
        set => SetProperty(ref _trackerNameDraft, value);
    }

    public string TrackerIconDraft
    {
        get => _trackerIconDraft;
        set => SetProperty(ref _trackerIconDraft, value);
    }

    public string TrackerDescriptionDraft
    {
        get => _trackerDescriptionDraft;
        set => SetProperty(ref _trackerDescriptionDraft, value);
    }

    public string SettingsErrorMessage
    {
        get => _settingsErrorMessage;
        set
        {
            if (SetProperty(ref _settingsErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasSettingsError));
            }
        }
    }

    public bool HasSettingsError => !string.IsNullOrWhiteSpace(SettingsErrorMessage);

    public EntryItemViewModel? PendingDeleteEntry
    {
        get => _pendingDeleteEntry;
        private set
        {
            if (SetProperty(ref _pendingDeleteEntry, value))
            {
                OnPropertyChanged(nameof(IsDeleteConfirmationVisible));
                OnPropertyChanged(nameof(DeleteConfirmationText));
            }
        }
    }

    public bool IsDeleteConfirmationVisible => PendingDeleteEntry is not null;

    public string DeleteConfirmationText => PendingDeleteEntry is null
        ? string.Empty
        : $"Delete the entry from {PendingDeleteEntry.Date.ToLocalTime():MMMM d, yyyy}? This action cannot be undone.";

    public void BeginNewEntry()
    {
        if (!CanEditEntries)
        {
            return;
        }

        _isEditingEntry = false;
        _editingEntry = null;
        EntryErrorMessage = string.Empty;
        BuildEntryFields();
        NotifyEntryFormChanged();
    }

    private void SaveEntry()
    {
        if (!CanEditEntries)
        {
            return;
        }

        if (!TryBuildAnswers(out Dictionary<Guid, object?> answers))
        {
            return;
        }

        try
        {
            if (_editingEntry is null)
            {
                Dictionary<Guid, object> providedAnswers = [];

                foreach (KeyValuePair<Guid, object?> answer in answers)
                {
                    if (answer.Value is not null)
                    {
                        providedAnswers.Add(answer.Key, answer.Value);
                    }
                }

                _store.AddEntry(Tracker, DateTimeOffset.Now, providedAnswers);
            }
            else
            {
                _store.UpdateEntry(Tracker, _editingEntry, _editingEntry.Date, answers);
            }

            _editingEntry = null;
            _isEditingEntry = false;
            EntryErrorMessage = string.Empty;
            BuildEntryFields();
            NotifyEntryFormChanged();
        }
        catch (Exception exception) when (
            exception is ArgumentException
                or InvalidOperationException
                or KeyNotFoundException)
        {
            EntryErrorMessage = exception.Message;
        }
    }

    private bool TryBuildAnswers(out Dictionary<Guid, object?> answers)
    {
        answers = [];

        foreach (EntryFieldInputViewModel input in EntryFields)
        {
            switch (input.Type)
            {
                case FieldType.Checkbox:
                    answers[input.FieldId] = input.BooleanValue;
                    break;

                case FieldType.Duration:
                    if (string.IsNullOrWhiteSpace(input.TextValue))
                    {
                        answers[input.FieldId] = null;
                        break;
                    }

                    if (!int.TryParse(
                            input.TextValue,
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out int duration)
                        || duration < 0)
                    {
                        EntryErrorMessage = $"'{input.Name}' must be a whole number of minutes (zero or greater).";
                        return false;
                    }

                    answers[input.FieldId] = duration;
                    break;

                case FieldType.Text:
                    answers[input.FieldId] = string.IsNullOrWhiteSpace(input.TextValue)
                        ? null
                        : input.TextValue;
                    break;
            }
        }

        EntryErrorMessage = string.Empty;
        return true;
    }

    private void CancelEntry()
    {
        _editingEntry = null;
        _isEditingEntry = false;
        EntryErrorMessage = string.Empty;
        BuildEntryFields();
        NotifyEntryFormChanged();
    }

    private void BeginEditEntry(EntryItemViewModel entry)
    {
        if (!CanEditEntries)
        {
            return;
        }

        _editingEntry = entry;
        _isEditingEntry = true;
        EntryErrorMessage = string.Empty;
        BuildEntryFields(entry.Values);
        NotifyEntryFormChanged();
    }

    private void RequestDeleteEntry(EntryItemViewModel entry)
    {
        if (CanEditEntries)
        {
            PendingDeleteEntry = entry;
        }
    }

    private void ConfirmDelete()
    {
        if (PendingDeleteEntry is null || !CanEditEntries)
        {
            return;
        }

        try
        {
            EntryItemViewModel deletingEntry = PendingDeleteEntry;
            _store.DeleteEntry(Tracker, deletingEntry);

            if (_editingEntry?.Id == deletingEntry.Id)
            {
                CancelEntry();
            }

            PendingDeleteEntry = null;
        }
        catch (Exception exception) when (
            exception is ArgumentException
                or InvalidOperationException
                or KeyNotFoundException)
        {
            EntryErrorMessage = exception.Message;
        }
    }

    private void OpenTrackerSettings()
    {
        TrackerNameDraft = Tracker.Name;
        TrackerIconDraft = Tracker.Icon;
        TrackerDescriptionDraft = Tracker.Description;
        SettingsErrorMessage = string.Empty;
        IsDeleteTrackerConfirmationVisible = false;
        IsTrackerSettingsVisible = true;
    }

    private void CancelTrackerSettings()
    {
        IsDeleteTrackerConfirmationVisible = false;
        IsTrackerSettingsVisible = false;
    }

    private void ConfirmDeleteTracker()
    {
        if (!IsDeleteTrackerConfirmationVisible)
        {
            return;
        }

        try
        {
            _store.DeleteTracker(Tracker);
        }
        catch (Exception exception)
        {
            SettingsErrorMessage = $"The tracker could not be deleted: {exception.Message}";
            return;
        }

        IsDeleteTrackerConfirmationVisible = false;
        _backAction();
    }

    private void SaveTrackerSettings()
    {
        try
        {
            _store.UpdateTrackerDetails(
                Tracker,
                TrackerNameDraft,
                TrackerIconDraft,
                TrackerDescriptionDraft);

            SettingsErrorMessage = string.Empty;
            IsTrackerSettingsVisible = false;
        }
        catch (Exception exception) when (
            exception is ArgumentException
                or InvalidOperationException
                or KeyNotFoundException)
        {
            SettingsErrorMessage = exception.Message;
        }
    }

    private void BuildEntryFields(IReadOnlyDictionary<Guid, object>? values = null)
    {
        EntryFields.Clear();

        foreach (FieldDefinition definition in Tracker.Fields)
        {
            EntryFieldInputViewModel input = new(definition);

            if (values is not null && values.TryGetValue(definition.Id, out object? value))
            {
                input.SetValue(value);
            }

            EntryFields.Add(input);
        }
    }

    private void AttachEntryActions()
    {
        foreach (EntryItemViewModel entry in Tracker.Entries)
        {
            entry.SetActions(BeginEditEntry, RequestDeleteEntry, () => CanEditEntries);
        }
    }

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        AttachEntryActions();
    }

    private void OnTrackerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TrackerItemViewModel.IsArchived))
        {
            OnPropertyChanged(nameof(CanEditEntries));
            OnPropertyChanged(nameof(IsArchived));
            OnPropertyChanged(nameof(IsArchiveNoticeVisible));
            OnPropertyChanged(nameof(IsActiveNoticeVisible));

            SaveEntryCommand.NotifyCanExecuteChanged();
            ArchiveTrackerCommand.NotifyCanExecuteChanged();
            RestoreTrackerCommand.NotifyCanExecuteChanged();
            AttachEntryActions();
        }

        if (e.PropertyName == nameof(TrackerItemViewModel.Fields))
        {
            BuildEntryFields();
        }
    }

    public void Dispose()
    {
        Tracker.PropertyChanged -= OnTrackerPropertyChanged;
        Tracker.Entries.CollectionChanged -= OnEntriesChanged;
    }

    private void NotifyEntryFormChanged()
    {
        OnPropertyChanged(nameof(EntryFormTitle));
        OnPropertyChanged(nameof(SaveEntryLabel));
        OnPropertyChanged(nameof(IsEditingEntry));
    }
}
