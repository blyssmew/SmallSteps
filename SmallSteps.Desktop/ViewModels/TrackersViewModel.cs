// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using SmallSteps.Domain.Fields;

namespace SmallSteps.Desktop.ViewModels;

public sealed class TrackersViewModel : ViewModelBase
{
    private readonly TrackerPreviewStore _store;
    private string _searchText = string.Empty;
    private bool _showArchived;
    private bool _isCreateFormVisible;
    private string _trackerNameDraft = string.Empty;
    private string _trackerIconDraft = "✨";
    private string _trackerDescriptionDraft = string.Empty;
    private string _formErrorMessage = string.Empty;

    public TrackersViewModel(TrackerPreviewStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        VisibleTrackers = new ObservableCollection<TrackerPreviewViewModel>();
        FieldDrafts = new ObservableCollection<TrackerFieldDraftViewModel>();
        _store.Trackers.CollectionChanged += OnTrackersChanged;
        foreach (TrackerPreviewViewModel tracker in _store.Trackers)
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

        AddFieldDraft("Notes", "Text");
        Refresh();
    }

    public ObservableCollection<TrackerPreviewViewModel> VisibleTrackers { get; }
    public ObservableCollection<TrackerFieldDraftViewModel> FieldDrafts { get; }
    public string PreviewNotice => "Preview only — edits are kept in memory and will reset when the app closes.";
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
        set => SetProperty(ref _isCreateFormVisible, value);
    }

    public string TrackerNameDraft
    {
        get => _trackerNameDraft;
        set
        {
            if (SetProperty(ref _trackerNameDraft, value))
            {
                ((RelayCommand)CreateTrackerCommand).NotifyCanExecuteChanged();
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

        foreach (TrackerPreviewViewModel tracker in _store.Trackers.Where(MatchesFilter))
        {
            VisibleTrackers.Add(tracker);
        }

        OnPropertyChanged(nameof(HasVisibleTrackers));
        OnPropertyChanged(nameof(HasNoVisibleTrackers));
    }

    private bool MatchesFilter(TrackerPreviewViewModel tracker)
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

    private void RefreshCanCreate()
    {
        ((RelayCommand)CreateTrackerCommand).NotifyCanExecuteChanged();
    }

    private void AddField() => AddFieldDraft();

    private void AddFieldDraft(string name = "New field", string type = "Text")
    {
        TrackerFieldDraftViewModel field = new(name, type);
        field.SetRemoveAction(RemoveField);
        field.PropertyChanged += (_, _) => RefreshCanCreate();
        FieldDrafts.Add(field);
        RefreshCanCreate();
    }

    private void RemoveField(TrackerFieldDraftViewModel field)
    {
        FieldDrafts.Remove(field);
        RefreshCanCreate();
    }

    private bool CanCreateTracker()
    {
        return !string.IsNullOrWhiteSpace(TrackerNameDraft)
            && FieldDrafts.Count > 0
            && FieldDrafts.All(field => !string.IsNullOrWhiteSpace(field.Name));
    }

    private void CreateTracker()
    {
        if (!CanCreateTracker())
        {
            FormErrorMessage = "Enter a tracker name and give every field a name.";
            return;
        }

        PreviewFieldDefinition[] fields = FieldDrafts.Select(field => new PreviewFieldDefinition(
            Guid.NewGuid(),
            field.Name.Trim(),
            Enum.Parse<FieldType>(field.SelectedType, ignoreCase: true))).ToArray();

        _store.CreateTracker(
            TrackerNameDraft.Trim(),
            string.IsNullOrWhiteSpace(TrackerIconDraft) ? "✨" : TrackerIconDraft.Trim(),
            TrackerDescriptionDraft.Trim(),
            fields);

        SearchText = string.Empty;
        ShowArchived = false;
        IsCreateFormVisible = false;
        TrackerNameDraft = string.Empty;
        TrackerIconDraft = "✨";
        TrackerDescriptionDraft = string.Empty;
        FormErrorMessage = string.Empty;
        FieldDrafts.Clear();
        AddFieldDraft("Notes", "Text");
        Refresh();
    }

    private void CancelCreate()
    {
        IsCreateFormVisible = false;
        FormErrorMessage = string.Empty;
        TrackerNameDraft = string.Empty;
        TrackerIconDraft = "✨";
        TrackerDescriptionDraft = string.Empty;
        FieldDrafts.Clear();
        AddFieldDraft("Notes", "Text");
    }

    private void OnTrackersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (TrackerPreviewViewModel tracker in e.OldItems)
            {
                tracker.PropertyChanged -= OnTrackerPropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (TrackerPreviewViewModel tracker in e.NewItems)
            {
                tracker.PropertyChanged += OnTrackerPropertyChanged;
            }
        }

        Refresh();
    }

    private void OnTrackerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TrackerPreviewViewModel.IsArchived)
            or nameof(TrackerPreviewViewModel.Name)
            or nameof(TrackerPreviewViewModel.Description))
        {
            Refresh();
        }
    }
}
