// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using SmallSteps.Desktop.Services;

public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly TrackerStore _store;
    private object? _currentPage;
    private string _activeNavigation = "Home";

    public MainWindowViewModel(DesktopServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _store = new TrackerStore(services, OpenTracker);
        _store.PinnedTrackers.CollectionChanged += OnPinnedTrackersChanged;

        HomePage = new HomeViewModel(_store);
        TrackersPage = new TrackersViewModel(_store);
        SettingsPage = new SettingsViewModel(services.DatabasePath, services.Preferences, services.DataTransfer, _store);

        ShowHomeCommand = new RelayCommand(ShowHome);
        ShowTrackersCommand = new RelayCommand(ShowTrackers);
        ShowSettingsCommand = new RelayCommand(ShowSettings);

        ShowHome();
    }

    public HomeViewModel HomePage { get; }
    public TrackersViewModel TrackersPage { get; }
    public SettingsViewModel SettingsPage { get; }
    public ObservableCollection<TrackerItemViewModel> PinnedTrackers => _store.PinnedTrackers;
    public bool HasPinnedTrackers => PinnedTrackers.Count > 0;

    public RelayCommand ShowHomeCommand { get; }
    public RelayCommand ShowTrackersCommand { get; }
    public RelayCommand ShowSettingsCommand { get; }

    public object? CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (ReferenceEquals(_currentPage, value))
            {
                return;
            }

            if (_currentPage is TrackerDetailViewModel previousDetail)
            {
                previousDetail.Dispose();
            }

            SetProperty(ref _currentPage, value);
        }
    }

    public bool IsHomeActive => _activeNavigation == "Home";
    public bool IsTrackersActive => _activeNavigation == "Trackers";
    public bool IsSettingsActive => _activeNavigation == "Settings";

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

    private void ShowSettings()
    {
        _activeNavigation = "Settings";
        CurrentPage = SettingsPage;
        NotifyNavigationChanged();
    }

    private void OpenTracker(TrackerItemViewModel tracker, bool startNewEntry)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        _activeNavigation = "Trackers";
        TrackerDetailViewModel detail = new(tracker, _store, ShowTrackers);
        CurrentPage = detail;

        if (startNewEntry)
        {
            detail.BeginNewEntry();
        }

        NotifyNavigationChanged();
    }

    private void OnPinnedTrackersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasPinnedTrackers));
    }

    private void NotifyNavigationChanged()
    {
        OnPropertyChanged(nameof(IsHomeActive));
        OnPropertyChanged(nameof(IsTrackersActive));
        OnPropertyChanged(nameof(IsSettingsActive));
    }
}
