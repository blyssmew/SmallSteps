
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.Collections.Generic;
using System.Linq;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Trackers;

public sealed class HomeAndTrackersViewModelTest
{
    [Fact]
    public void HomeViewModel_ShouldHandleEmptyStoreAndRefreshArchivedAndRecentItems()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        HomeViewModel empty = new(store);

        Assert.True(empty.HasNoTrackers);
        Assert.True(empty.HasNoRecentEntries);
        Assert.Empty(empty.Trackers);
        Assert.Empty(empty.RecentEntries);
        Assert.Contains(DateTime.Now.ToString("MMMM d"), empty.CurrentDateLabel);
        Assert.Contains("saved locally", empty.DataNotice);
        Assert.Throws<ArgumentNullException>(() => new HomeViewModel(null!));

        TrackerStore populatedStore = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel active = populatedStore.CreateTracker(
            "Active",
            "✨",
            string.Empty,
            [new FieldDefinition("Notes", FieldType.Text, 0)]);
        TrackerItemViewModel archived = populatedStore.CreateTracker(
            "Archived",
            "📦",
            string.Empty,
            [new FieldDefinition("Notes", FieldType.Text, 0)]);

        Guid activeFieldId = active.Fields[0].Id;
        for (int index = 0; index < 10; index++)
        {
            populatedStore.AddEntry(
                active,
                new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero).AddDays(index),
                new Dictionary<Guid, object> { [activeFieldId] = $"Entry {index}" });
        }

        populatedStore.ArchiveTracker(archived);
        populatedStore.AddEntry(
            active,
            DateTimeOffset.UtcNow.AddDays(1),
            new Dictionary<Guid, object> { [activeFieldId] = "Future dated entry" });

        HomeViewModel viewModel = new(populatedStore);

        Assert.False(viewModel.HasNoTrackers);
        Assert.False(viewModel.HasNoRecentEntries);
        Assert.Single(viewModel.Trackers);
        Assert.Same(active, viewModel.Trackers[0]);
        Assert.Equal(8, viewModel.RecentEntries.Count);
        Assert.Equal(
            viewModel.RecentEntries.OrderByDescending(entry => entry.Date).Select(entry => entry.Id),
            viewModel.RecentEntries.Select(entry => entry.Id));
        Assert.DoesNotContain(viewModel.RecentEntries, entry => entry.TrackerName == archived.Name);

        populatedStore.ArchiveTracker(active);
        viewModel.Refresh();
        Assert.True(viewModel.HasNoTrackers);
        Assert.True(viewModel.HasNoRecentEntries);
    }

    [Fact]
    public void TrackersViewModel_ShouldFilterByArchiveNameAndDescriptionAndTrackCollectionChanges()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackerItemViewModel voice = store.CreateTracker(
            "Voice diary",
            "🎙️",
            "Daily vocal practice",
            [new FieldDefinition("Notes", FieldType.Text, 0)]);
        TrackerItemViewModel reading = store.CreateTracker(
            "Reading",
            "📚",
            "Books and articles",
            [new FieldDefinition("Pages", FieldType.Duration, 0)]);
        TrackerItemViewModel archived = store.CreateTracker(
            "Old habits",
            "🗃️",
            "Former routine",
            [new FieldDefinition("Notes", FieldType.Text, 0)]);
        store.ArchiveTracker(archived);

        TrackersViewModel viewModel = new(store);
        Assert.Equal(2, viewModel.VisibleTrackers.Count);
        Assert.True(viewModel.HasVisibleTrackers);
        Assert.False(viewModel.HasNoVisibleTrackers);
        Assert.Equal("Show archived", viewModel.ArchiveToggleText);
        Assert.Equal("No trackers found", viewModel.EmptyStateTitle);
        Assert.Contains("create your first", viewModel.EmptyStateDescription);
        Assert.Contains(TrackerTemplateCatalog.BlankTemplateName, viewModel.TemplateOptions);
        Assert.Contains("saved locally", viewModel.DataNotice);

        viewModel.SearchText = "VOCAL";
        Assert.Single(viewModel.VisibleTrackers);
        Assert.Same(voice, viewModel.VisibleTrackers[0]);

        viewModel.SearchText = "articles";
        Assert.Single(viewModel.VisibleTrackers);
        Assert.Same(reading, viewModel.VisibleTrackers[0]);

        viewModel.SearchText = "not present";
        Assert.Empty(viewModel.VisibleTrackers);
        Assert.True(viewModel.HasNoVisibleTrackers);

        viewModel.SearchText = string.Empty;
        viewModel.ToggleArchiveFilterCommand.Execute(null);
        Assert.True(viewModel.ShowArchived);
        Assert.Equal("Show active", viewModel.ArchiveToggleText);
        Assert.Equal("No archived trackers", viewModel.EmptyStateTitle);
        Assert.Contains("Archived trackers", viewModel.EmptyStateDescription);
        Assert.Single(viewModel.VisibleTrackers);
        Assert.Same(archived, viewModel.VisibleTrackers[0]);

        store.RestoreTracker(archived);
        Assert.Empty(viewModel.VisibleTrackers);

        viewModel.ShowArchived = false;
        Assert.Equal(3, viewModel.VisibleTrackers.Count);

        viewModel.SearchText = "voice diary";
        store.UpdateTrackerDetails(voice, "Renamed diary", "🎙️", "Updated practice description");
        Assert.Empty(viewModel.VisibleTrackers);
        viewModel.SearchText = "updated practice";
        Assert.Same(voice, Assert.Single(viewModel.VisibleTrackers));

        Assert.Throws<ArgumentNullException>(() => new TrackersViewModel(null!));
    }

    [Fact]
    public void TrackersViewModel_ShouldCreateTrackerFromTemplateAndResetForm()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackersViewModel viewModel = new(store);

        viewModel.ShowCreateFormCommand.Execute(null);
        Assert.True(viewModel.IsCreateFormVisible);
        Assert.False(viewModel.IsTrackerContentVisible);
        Assert.Equal("", viewModel.FormErrorMessage);
        Assert.Single(viewModel.FieldDrafts);
        Assert.Equal("Notes", viewModel.FieldDrafts[0].Name);

        viewModel.SelectedTemplateName = "Vocalisation";
        Assert.Equal("Vocalisation", viewModel.TrackerNameDraft);
        Assert.Equal("🗣️", viewModel.TrackerIconDraft);
        Assert.Equal(3, viewModel.FieldDrafts.Count);
        Assert.Equal(new[] { FieldType.Checkbox, FieldType.Duration, FieldType.Text },
            viewModel.FieldDrafts.Select(draft => Enum.Parse<FieldType>(draft.SelectedType)));
        Assert.Contains("practice status", viewModel.SelectedTemplateDescription);

        viewModel.CreateTrackerCommand.Execute(null);

        TrackerItemViewModel created = Assert.Single(store.Trackers);
        Assert.Equal("Vocalisation", created.Name);
        Assert.Equal("🗣️", created.Icon);
        Assert.Equal(3, created.Fields.Count);
        Assert.False(viewModel.IsCreateFormVisible);
        Assert.True(viewModel.IsTrackerContentVisible);
        Assert.Equal(string.Empty, viewModel.FormErrorMessage);
        Assert.Equal(string.Empty, viewModel.TrackerNameDraft);
        Assert.Equal(TrackerTemplateCatalog.BlankTemplateName, viewModel.SelectedTemplateName);
        Assert.Single(viewModel.FieldDrafts);
    }

    [Fact]
    public void TrackersViewModel_ShouldValidateDraftsHandleInvalidTypesAndCancel()
    {
        using DesktopTestHost host = new();
        TrackersViewModel viewModel = new(new TrackerStore(host.Services, (_, _) => { }));
        viewModel.ShowCreateFormCommand.Execute(null);

        Assert.False(viewModel.CreateTrackerCommand.CanExecute(null));
        viewModel.CreateTrackerCommand.Execute(null);
        Assert.True(viewModel.HasFormError);
        Assert.Contains("tracker name", viewModel.FormErrorMessage);

        viewModel.TrackerNameDraft = "Test tracker";
        Assert.True(viewModel.CreateTrackerCommand.CanExecute(null));
        viewModel.FieldDrafts[0].Name = "   ";
        Assert.False(viewModel.CreateTrackerCommand.CanExecute(null));
        viewModel.FieldDrafts[0].Name = "Notes";
        Assert.True(viewModel.CreateTrackerCommand.CanExecute(null));

        viewModel.FieldDrafts[0].SelectedType = "NotAFieldType";
        viewModel.CreateTrackerCommand.Execute(null);
        Assert.True(viewModel.HasFormError);
        Assert.Contains("NotAFieldType", viewModel.FormErrorMessage);
        Assert.Empty(host.Services.GetAllTrackers.Execute());

        viewModel.FieldDrafts[0].SelectedType = "Text";
        viewModel.AddFieldCommand.Execute(null);
        Assert.Equal(2, viewModel.FieldDrafts.Count);
        viewModel.FieldDrafts[1].RemoveCommand.Execute(null);
        Assert.Single(viewModel.FieldDrafts);

        viewModel.CancelCreateCommand.Execute(null);
        Assert.False(viewModel.IsCreateFormVisible);
        Assert.False(viewModel.HasFormError);
        Assert.Equal(string.Empty, viewModel.TrackerNameDraft);
        Assert.Single(viewModel.FieldDrafts);
    }

    [Fact]
    public void TrackersViewModel_ShouldHandleInvalidTemplateAndRestoreFilterAfterCreate()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackersViewModel viewModel = new(store);

        Assert.Throws<ArgumentException>(() => viewModel.SelectedTemplateName = "missing template");

        viewModel.SearchText = "no match";
        viewModel.ShowArchived = true;
        viewModel.ShowCreateFormCommand.Execute(null);
        viewModel.TrackerNameDraft = "  Created from form  ";
        viewModel.TrackerIconDraft = "   ";
        viewModel.TrackerDescriptionDraft = "  Description with spacing  ";
        viewModel.FieldDrafts[0].Name = " Notes ";
        viewModel.CreateTrackerCommand.Execute(null);

        Assert.False(viewModel.ShowArchived);
        Assert.Equal(string.Empty, viewModel.SearchText);
        TrackerItemViewModel created = Assert.Single(viewModel.VisibleTrackers);
        Assert.Equal("Created from form", created.Name);
        Assert.Equal("✨", created.Icon);
        Assert.Equal("Description with spacing", created.Description);
        Assert.Equal("Notes", created.Fields[0].Name);
    }
    [Fact]
    public void TrackersViewModel_ShouldRefreshOnStoreResetAndUnsubscribeRemovedItems()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        TrackersViewModel viewModel = new(store);
        TrackerItemViewModel added = store.CreateTracker(
            "Added", "✨", "added description", [new FieldDefinition("Notes", FieldType.Text, 0)]);

        Assert.Same(added, Assert.Single(viewModel.VisibleTrackers));

        store.Reload();
        Assert.Same(added, Assert.Single(viewModel.VisibleTrackers));

        Tracker model = host.Services.GetAllTrackers.Execute().Single();
        model.Rename("Changed externally");
        new SmallSteps.Infrastructure.Persistence.SqliteTrackerRepository(
            new SmallSteps.Infrastructure.Persistence.SqliteConnectionFactory(host.Services.DatabasePath)).Update(model);
        store.Reload();

        Assert.Equal("Changed externally", Assert.Single(viewModel.VisibleTrackers).Name);

        store.DeleteTracker(added);
        Assert.Empty(viewModel.VisibleTrackers);

        // A removed item no longer participates in the view model's live filter.
        Tracker detachedModel = Tracker.Rehydrate(
            added.Id, "Detached rename", added.Icon, added.Description, false, added.Fields);
        added.Update(detachedModel, []);
        Assert.Empty(viewModel.VisibleTrackers);
    }

}