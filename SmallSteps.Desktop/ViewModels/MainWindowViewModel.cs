// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.Specialized;
using System.ComponentModel;

namespace SmallSteps.Desktop.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly TrackerPreviewStore _previewStore;
    private object? _currentPage;
    private string _activeNavigation = "Home";

    public MainWindowViewModel()
    {
        _previewStore = new TrackerPreviewStore(OpenTracker);
        _previewStore.Trackers.CollectionChanged += OnTrackersChanged;
        foreach (TrackerPreviewViewModel tracker in _previewStore.Trackers)
        {
            tracker.PropertyChanged += OnTrackerPropertyChanged;
        }

        HomePage = new HomeViewModel(_previewStore);
        TrackersPage = new TrackersViewModel(_previewStore);
        SettingsPage = new SettingsViewModel();

        ShowHomeCommand = new RelayCommand(ShowHome);
        ShowTrackersCommand = new RelayCommand(ShowTrackers);
        ShowTrackerDetailCommand = new RelayCommand(ShowPinnedTracker);
        ShowSettingsCommand = new RelayCommand(ShowSettings);

        ShowHome();
    }

    public HomeViewModel HomePage { get; }
    public TrackersViewModel TrackersPage { get; }
    public SettingsViewModel SettingsPage { get; }

    public RelayCommand ShowHomeCommand { get; }
    public RelayCommand ShowTrackersCommand { get; }
    public RelayCommand ShowTrackerDetailCommand { get; }
    public RelayCommand ShowSettingsCommand { get; }

    public object? CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public bool IsHomeActive => _activeNavigation == "Home";
    public bool IsTrackersActive => _activeNavigation == "Trackers";
    public bool IsPinnedTrackerActive => _activeNavigation == "Pinned";
    public bool IsSettingsActive => _activeNavigation == "Settings";
    public string PinnedTrackerName => _previewStore.PinnedTracker?.Name ?? "No pinned tracker";

    private void ShowHome()
    {
        HomePage.Refresh();
        _activeNavigation = "Home";
        CurrentPage = HomePage;
        NotifyNavigationChanged();
    }

    private void ShowTrackers()
    {
        TrackersPage.Refresh();
        _activeNavigation = "Trackers";
        CurrentPage = TrackersPage;
        NotifyNavigationChanged();
    }

    private void ShowPinnedTracker()
    {
        TrackerPreviewViewModel? tracker = _previewStore.PinnedTracker;
        if (tracker is null)
        {
            ShowTrackers();
            return;
        }

        _activeNavigation = "Pinned";
        CurrentPage = new TrackerDetailViewModel(tracker, ShowTrackers);
        NotifyNavigationChanged();
    }

    private void ShowSettings()
    {
        _activeNavigation = "Settings";
        CurrentPage = SettingsPage;
        NotifyNavigationChanged();
    }

    private void OpenTracker(TrackerPreviewViewModel tracker, bool startNewEntry)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        _activeNavigation = "Trackers";
        TrackerDetailViewModel detail = new(tracker, ShowTrackers);
        CurrentPage = detail;

        if (startNewEntry)
        {
            detail.BeginNewEntry();
        }

        NotifyNavigationChanged();
    }

    private void OnTrackersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (TrackerPreviewViewModel tracker in e.NewItems)
            {
                tracker.PropertyChanged += OnTrackerPropertyChanged;
            }
        }

        if (e.OldItems is not null)
        {
            foreach (TrackerPreviewViewModel tracker in e.OldItems)
            {
                tracker.PropertyChanged -= OnTrackerPropertyChanged;
            }
        }

        OnPropertyChanged(nameof(PinnedTrackerName));
    }

    private void OnTrackerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TrackerPreviewViewModel.Name)
            or nameof(TrackerPreviewViewModel.IsArchived))
        {
            OnPropertyChanged(nameof(PinnedTrackerName));
        }
    }

    private void NotifyNavigationChanged()
    {
        OnPropertyChanged(nameof(IsHomeActive));
        OnPropertyChanged(nameof(IsTrackersActive));
        OnPropertyChanged(nameof(IsPinnedTrackerActive));
        OnPropertyChanged(nameof(IsSettingsActive));
        OnPropertyChanged(nameof(PinnedTrackerName));
    }
}
