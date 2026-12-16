// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using SmallSteps.Domain.Fields;

namespace SmallSteps.Desktop.ViewModels;

public sealed class TrackerDetailViewModel : ViewModelBase
{
    private readonly Action _backAction;
    private bool _isTrackerSettingsVisible;
    private string _trackerNameDraft = string.Empty;
    private string _trackerIconDraft = string.Empty;
    private string _trackerDescriptionDraft = string.Empty;
    private bool _isEditingEntry;
    private EntryPreviewViewModel? _editingEntry;
    private EntryPreviewViewModel? _pendingDeleteEntry;
    private string _entryErrorMessage = string.Empty;
    private string _settingsErrorMessage = string.Empty;

    public TrackerDetailViewModel(TrackerPreviewViewModel tracker, Action backAction)
    {
        Tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _backAction = backAction ?? throw new ArgumentNullException(nameof(backAction));

        EntryFields = new ObservableCollection<EntryFieldInputViewModel>();
        SaveEntryCommand = new RelayCommand(SaveEntry, () => CanEditEntries);
        CancelEntryCommand = new RelayCommand(CancelEntry);
        OpenTrackerSettingsCommand = new RelayCommand(OpenTrackerSettings);
        SaveTrackerSettingsCommand = new RelayCommand(SaveTrackerSettings);
        CancelTrackerSettingsCommand = new RelayCommand(() => IsTrackerSettingsVisible = false);
        ArchiveTrackerCommand = new RelayCommand(() => Tracker.IsArchived = true);
        RestoreTrackerCommand = new RelayCommand(() => Tracker.IsArchived = false);
        BackCommand = new RelayCommand(_backAction);
        ConfirmDeleteCommand = new RelayCommand(ConfirmDelete);
        CancelDeleteCommand = new RelayCommand(() => PendingDeleteEntry = null);

        Tracker.Entries.CollectionChanged += (_, _) => AttachEntryActions();
        Tracker.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TrackerPreviewViewModel.IsArchived))
            {
                OnPropertyChanged(nameof(CanEditEntries));
                OnPropertyChanged(nameof(IsArchived));
                OnPropertyChanged(nameof(IsArchiveNoticeVisible));
                OnPropertyChanged(nameof(IsActiveNoticeVisible));
                SaveEntryCommand.NotifyCanExecuteChanged();
                AttachEntryActions();
            }
        };
        AttachEntryActions();
        BuildEntryFields();
    }

    public TrackerPreviewViewModel Tracker { get; }
    public ObservableCollection<EntryFieldInputViewModel> EntryFields { get; }

    public RelayCommand SaveEntryCommand { get; }
    public RelayCommand CancelEntryCommand { get; }
    public RelayCommand OpenTrackerSettingsCommand { get; }
    public RelayCommand SaveTrackerSettingsCommand { get; }
    public RelayCommand CancelTrackerSettingsCommand { get; }
    public RelayCommand ArchiveTrackerCommand { get; }
    public RelayCommand RestoreTrackerCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand ConfirmDeleteCommand { get; }
    public RelayCommand CancelDeleteCommand { get; }

    public bool CanEditEntries => !Tracker.IsArchived;
    public bool IsArchived => Tracker.IsArchived;
    public bool IsEditingEntry => _isEditingEntry;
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

    public EntryPreviewViewModel? PendingDeleteEntry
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
        : $"Delete the entry from {PendingDeleteEntry.Date.ToLocalTime():MMMM d, yyyy}? This cannot be undone in this preview.";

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
        OnPropertyChanged(nameof(EntryFormTitle));
        OnPropertyChanged(nameof(SaveEntryLabel));
        OnPropertyChanged(nameof(IsEditingEntry));
    }

    private void SaveEntry()
    {
        if (!CanEditEntries)
        {
            return;
        }

        if (!TryBuildAnswers(out Dictionary<Guid, object> answers))
        {
            return;
        }

        if (_editingEntry is null)
        {
            Tracker.AddEntry(DateTimeOffset.Now, answers);
        }
        else
        {
            _editingEntry.Update(_editingEntry.Date, answers);
        }

        _editingEntry = null;
        _isEditingEntry = false;
        EntryErrorMessage = string.Empty;
        BuildEntryFields();
        OnPropertyChanged(nameof(EntryFormTitle));
        OnPropertyChanged(nameof(SaveEntryLabel));
        OnPropertyChanged(nameof(IsEditingEntry));
    }

    private bool TryBuildAnswers(out Dictionary<Guid, object> answers)
    {
        answers = new Dictionary<Guid, object>();

        foreach (EntryFieldInputViewModel field in EntryFields)
        {
            switch (field.Type)
            {
                case FieldType.Checkbox:
                    answers[field.FieldId] = field.BooleanValue;
                    break;

                case FieldType.Duration:
                    if (string.IsNullOrWhiteSpace(field.TextValue))
                    {
                        break;
                    }

                    if (!int.TryParse(field.TextValue, NumberStyles.None, CultureInfo.InvariantCulture, out int duration)
                        || duration < 0)
                    {
                        EntryErrorMessage = $"'{field.Name}' must be a whole number of minutes (zero or greater).";
                        return false;
                    }

                    answers[field.FieldId] = duration;
                    break;

                case FieldType.Text:
                    if (!string.IsNullOrWhiteSpace(field.TextValue))
                    {
                        answers[field.FieldId] = field.TextValue;
                    }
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
        OnPropertyChanged(nameof(EntryFormTitle));
        OnPropertyChanged(nameof(SaveEntryLabel));
        OnPropertyChanged(nameof(IsEditingEntry));
    }

    private void BeginEditEntry(EntryPreviewViewModel entry)
    {
        if (!CanEditEntries)
        {
            return;
        }

        _editingEntry = entry;
        _isEditingEntry = true;
        EntryErrorMessage = string.Empty;
        BuildEntryFields(entry.Values);
        OnPropertyChanged(nameof(EntryFormTitle));
        OnPropertyChanged(nameof(SaveEntryLabel));
        OnPropertyChanged(nameof(IsEditingEntry));
    }

    private void RequestDeleteEntry(EntryPreviewViewModel entry)
    {
        if (CanEditEntries)
        {
            PendingDeleteEntry = entry;
        }
    }

    private void ConfirmDelete()
    {
        if (PendingDeleteEntry is not null)
        {
            Tracker.RemoveEntry(PendingDeleteEntry);
            if (ReferenceEquals(_editingEntry, PendingDeleteEntry))
            {
                CancelEntry();
            }
            PendingDeleteEntry = null;
        }
    }

    private void OpenTrackerSettings()
    {
        TrackerNameDraft = Tracker.Name;
        TrackerIconDraft = Tracker.Icon;
        TrackerDescriptionDraft = Tracker.Description;
        SettingsErrorMessage = string.Empty;
        IsTrackerSettingsVisible = true;
    }

    private void SaveTrackerSettings()
    {
        if (string.IsNullOrWhiteSpace(TrackerNameDraft))
        {
            SettingsErrorMessage = "A tracker name is required.";
            return;
        }

        Tracker.Name = TrackerNameDraft.Trim();
        Tracker.Icon = string.IsNullOrWhiteSpace(TrackerIconDraft) ? "✨" : TrackerIconDraft.Trim();
        Tracker.Description = TrackerDescriptionDraft.Trim();
        SettingsErrorMessage = string.Empty;
        IsTrackerSettingsVisible = false;
    }

    private void BuildEntryFields(IReadOnlyDictionary<Guid, object>? values = null)
    {
        EntryFields.Clear();

        foreach (PreviewFieldDefinition field in Tracker.Fields)
        {
            EntryFieldInputViewModel input = new(field);
            if (values is not null && values.TryGetValue(field.Id, out object? value))
            {
                input.SetValue(value);
            }

            EntryFields.Add(input);
        }
    }

    private void AttachEntryActions()
    {
        foreach (EntryPreviewViewModel entry in Tracker.Entries)
        {
            entry.SetActions(BeginEditEntry, RequestDeleteEntry, () => CanEditEntries);
        }
    }
}
