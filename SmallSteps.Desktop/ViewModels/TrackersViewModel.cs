// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using SmallSteps.Domain.Fields;

public sealed class TrackersViewModel : ViewModelBase
{
    private readonly TrackerStore _store;
    private string _searchText = string.Empty;
    private bool _showArchived;
    private bool _isCreateFormVisible;
    private string _trackerNameDraft = string.Empty;
    private string _trackerIconDraft = "✨";
    private string _trackerDescriptionDraft = string.Empty;
    private string _selectedTemplateName = TrackerTemplateCatalog.BlankTemplateName;
    private string _formErrorMessage = string.Empty;

    public TrackersViewModel(TrackerStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));

        TemplateOptions = TrackerTemplateCatalog.All
            .Select(template => template.Name)
            .ToArray();
        VisibleTrackers = new ObservableCollection<TrackerItemViewModel>();
        FieldDrafts = new ObservableCollection<TrackerFieldDraftViewModel>();

        _store.Trackers.CollectionChanged += OnTrackersChanged;
        foreach (TrackerItemViewModel tracker in _store.Trackers)
        {
            tracker.PropertyChanged += OnTrackerPropertyChanged;
        }

        AddFieldCommand = new RelayCommand(AddField);
        ToggleArchiveFilterCommand = new RelayCommand(() => ShowArchived = !ShowArchived);
        ShowCreateFormCommand = new RelayCommand(() =>
        {
            IsCreateFormVisible = true;
            FormErrorMessage = string.Empty;
        });
        CancelCreateCommand = new RelayCommand(CancelCreate);
        CreateTrackerCommand = new RelayCommand(CreateTracker, CanCreateTracker);

        ResetCreateForm();
        Refresh();
    }

    public ObservableCollection<TrackerItemViewModel> VisibleTrackers { get; }
    public ObservableCollection<TrackerFieldDraftViewModel> FieldDrafts { get; }
    public IReadOnlyList<string> TemplateOptions { get; }

    public string DataNotice => "Your trackers and entries are saved locally on this device.";
    public string ArchiveToggleText => ShowArchived ? "Show active" : "Show archived";
    public string EmptyStateTitle => ShowArchived ? "No archived trackers" : "No trackers found";
    public string EmptyStateDescription => ShowArchived
        ? "Archived trackers will appear here."
        : "Try another search or create your first tracker.";
    public bool HasVisibleTrackers => VisibleTrackers.Count > 0;
    public bool HasNoVisibleTrackers => VisibleTrackers.Count == 0;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                Refresh();
            }
        }
    }

    public bool ShowArchived
    {
        get => _showArchived;
        set
        {
            if (SetProperty(ref _showArchived, value))
            {
                OnPropertyChanged(nameof(ArchiveToggleText));
                OnPropertyChanged(nameof(EmptyStateTitle));
                OnPropertyChanged(nameof(EmptyStateDescription));
                Refresh();
            }
        }
    }

    public bool IsCreateFormVisible
    {
        get => _isCreateFormVisible;
        set
        {
            if (SetProperty(ref _isCreateFormVisible, value))
            {
                OnPropertyChanged(nameof(IsTrackerContentVisible));
            }
        }
    }

    /// <summary>
    /// The tracker grid and its empty state are hidden while the create form
    /// occupies the page's scrollable content area.
    /// </summary>
    public bool IsTrackerContentVisible => !IsCreateFormVisible;

    public string TrackerNameDraft
    {
        get => _trackerNameDraft;
        set
        {
            if (SetProperty(ref _trackerNameDraft, value))
            {
                CreateTrackerCommand.NotifyCanExecuteChanged();
            }
        }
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

    public string SelectedTemplateName
    {
        get => _selectedTemplateName;
        set
        {
            if (SetProperty(ref _selectedTemplateName, value))
            {
                ApplySelectedTemplate();
                OnPropertyChanged(nameof(SelectedTemplateDescription));
            }
        }
    }

    public string SelectedTemplateDescription =>
        $"{TrackerTemplateCatalog.GetByName(SelectedTemplateName).HelpText} "
        + "Selecting another template replaces the current draft details and fields.";

    public string FormErrorMessage
    {
        get => _formErrorMessage;
        set
        {
            if (SetProperty(ref _formErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasFormError));
            }
        }
    }

    public bool HasFormError => !string.IsNullOrWhiteSpace(FormErrorMessage);

    public RelayCommand AddFieldCommand { get; }
    public RelayCommand ToggleArchiveFilterCommand { get; }
    public RelayCommand ShowCreateFormCommand { get; }
    public RelayCommand CancelCreateCommand { get; }
    public RelayCommand CreateTrackerCommand { get; }

    public void Refresh()
    {
        VisibleTrackers.Clear();

        foreach (TrackerItemViewModel tracker in _store.Trackers.Where(MatchesFilter))
        {
            VisibleTrackers.Add(tracker);
        }

        OnPropertyChanged(nameof(HasVisibleTrackers));
        OnPropertyChanged(nameof(HasNoVisibleTrackers));
    }

    private bool MatchesFilter(TrackerItemViewModel tracker)
    {
        if (tracker.IsArchived != ShowArchived)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return tracker.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || tracker.Description.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshCanCreate() => CreateTrackerCommand.NotifyCanExecuteChanged();

    private void AddField() => AddFieldDraft();

    private void AddFieldDraft(string name = "New field", string type = "Text")
    {
        TrackerFieldDraftViewModel draft = new(name, type);
        draft.SetRemoveAction(RemoveField);
        draft.PropertyChanged += (_, _) => RefreshCanCreate();
        FieldDrafts.Add(draft);
        RefreshCanCreate();
    }

    private void RemoveField(TrackerFieldDraftViewModel draft)
    {
        FieldDrafts.Remove(draft);
        RefreshCanCreate();
    }

    private bool CanCreateTracker()
    {
        return !string.IsNullOrWhiteSpace(TrackerNameDraft)
            && FieldDrafts.Count > 0
            && FieldDrafts.All(draft => !string.IsNullOrWhiteSpace(draft.Name));
    }

    private void CreateTracker()
    {
        if (!CanCreateTracker())
        {
            FormErrorMessage = "Enter a tracker name and give every field a name.";
            return;
        }

        try
        {
            FieldDefinition[] fields = FieldDrafts
                .Select((draft, index) => new FieldDefinition(
                    draft.Name.Trim(),
                    Enum.Parse<FieldType>(draft.SelectedType, ignoreCase: true),
                    index))
                .ToArray();

            _store.CreateTracker(
                TrackerNameDraft.Trim(),
                string.IsNullOrWhiteSpace(TrackerIconDraft) ? "✨" : TrackerIconDraft.Trim(),
                TrackerDescriptionDraft.Trim(),
                fields);

            SearchText = string.Empty;
            ShowArchived = false;
            IsCreateFormVisible = false;
            ResetCreateForm();
            Refresh();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            FormErrorMessage = exception.Message;
        }
    }

    private void CancelCreate()
    {
        IsCreateFormVisible = false;
        FormErrorMessage = string.Empty;
        ResetCreateForm();
    }

    private void ResetCreateForm()
    {
        _selectedTemplateName = TrackerTemplateCatalog.BlankTemplateName;
        OnPropertyChanged(nameof(SelectedTemplateName));
        OnPropertyChanged(nameof(SelectedTemplateDescription));
        ApplySelectedTemplate();
    }

    private void ApplySelectedTemplate()
    {
        TrackerTemplateDefinition template = TrackerTemplateCatalog.GetByName(SelectedTemplateName);

        TrackerNameDraft = template.SuggestedTrackerName;
        TrackerIconDraft = template.Icon;
        TrackerDescriptionDraft = template.Description;

        FieldDrafts.Clear();
        foreach ((string fieldName, FieldType type) in template.Fields)
        {
            AddFieldDraft(fieldName, type.ToString());
        }
    }

    private void OnTrackersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            Refresh();
            return;
        }

        if (e.OldItems is not null)
        {
            foreach (TrackerItemViewModel tracker in e.OldItems)
            {
                tracker.PropertyChanged -= OnTrackerPropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (TrackerItemViewModel tracker in e.NewItems)
            {
                tracker.PropertyChanged += OnTrackerPropertyChanged;
            }
        }

        Refresh();
    }

    private void OnTrackerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TrackerItemViewModel.IsArchived)
            or nameof(TrackerItemViewModel.Name)
            or nameof(TrackerItemViewModel.Description))
        {
            Refresh();
        }
    }
}
