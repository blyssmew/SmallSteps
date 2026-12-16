// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace SmallSteps.Desktop.ViewModels;

public sealed class HomeViewModel : ViewModelBase
{
    private readonly TrackerPreviewStore _store;

    public HomeViewModel(TrackerPreviewStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        Trackers = new ObservableCollection<TrackerPreviewViewModel>();
        RecentEntries = new ObservableCollection<EntryPreviewViewModel>();
        Refresh();
    }

    public ObservableCollection<TrackerPreviewViewModel> Trackers { get; }
    public ObservableCollection<EntryPreviewViewModel> RecentEntries { get; }
    public string CurrentDateLabel => DateTime.Now.ToString("dddd, MMMM d");
    public string PreviewNotice => "This is temporary preview data. Your saved trackers will appear here after desktop storage is connected.";

    public void Refresh()
    {
        Trackers.Clear();
        foreach (TrackerPreviewViewModel tracker in _store.Trackers.Where(item => !item.IsArchived))
        {
            Trackers.Add(tracker);
        }

        RecentEntries.Clear();
        foreach (EntryPreviewViewModel entry in _store.Trackers
                     .SelectMany(tracker => tracker.Entries)
                     .OrderByDescending(entry => entry.Date)
                     .Take(8))
        {
            RecentEntries.Add(entry);
        }

        OnPropertyChanged(nameof(CurrentDateLabel));
    }
}
