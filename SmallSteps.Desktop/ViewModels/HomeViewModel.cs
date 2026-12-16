// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.Collections.ObjectModel;
using System.Linq;

public sealed class HomeViewModel : ViewModelBase
{
    private readonly TrackerStore _store;

    public HomeViewModel(TrackerStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        Trackers = new ObservableCollection<TrackerItemViewModel>();
        RecentEntries = new ObservableCollection<EntryItemViewModel>();
        Refresh();
    }

    public ObservableCollection<TrackerItemViewModel> Trackers { get; }
    public ObservableCollection<EntryItemViewModel> RecentEntries { get; }
    public bool HasNoTrackers => Trackers.Count == 0;
    public bool HasNoRecentEntries => RecentEntries.Count == 0;
    public string CurrentDateLabel => DateTime.Now.ToString("dddd, MMMM d");
    public string DataNotice => "Your trackers and entries are saved locally on this device.";

    public void Refresh()
    {
        Trackers.Clear();

        foreach (TrackerItemViewModel tracker in _store.Trackers.Where(item => !item.IsArchived))
        {
            Trackers.Add(tracker);
        }

        RecentEntries.Clear();

        foreach (EntryItemViewModel entry in _store.Trackers
                     .Where(tracker => !tracker.IsArchived)
                     .SelectMany(tracker => tracker.Entries)
                     .OrderByDescending(entry => entry.Date)
                     .Take(8))
        {
            RecentEntries.Add(entry);
        }

        OnPropertyChanged(nameof(HasNoTrackers));
        OnPropertyChanged(nameof(HasNoRecentEntries));
        OnPropertyChanged(nameof(CurrentDateLabel));
    }
}
