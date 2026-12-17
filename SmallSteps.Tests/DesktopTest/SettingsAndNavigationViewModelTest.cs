
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Styling;
using SmallSteps.Desktop;
using SmallSteps.Desktop.Services;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Domain.Fields;

public sealed class SettingsAndNavigationViewModelTest
{
    [Fact]
    public void SettingsViewModel_ShouldHandleUnknownFallbackModeAndReloadFailure()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new(host.Services, (_, _) => { });
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            store);

        MethodInfo selectMode = typeof(SettingsViewModel).GetMethod(
            "SelectThemeMode",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        selectMode.Invoke(viewModel, [(AppThemeMode)999]);
        Assert.Contains("Follows your device", viewModel.SelectedThemeModeDescription);

        viewModel.RequestImportCommand.Execute(null);
        byte[] invalid = System.Text.Encoding.UTF8.GetBytes("{invalid");
        viewModel.ImportJson(new MemoryStream(invalid));
        Assert.StartsWith("Import failed:", viewModel.StatusMessage);
    }

    [Fact]
    public void SettingsViewModel_ShouldSelectAndDescribePalettesAndThemeModes()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new TrackerStore(host.Services, (_, _) => { });
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            store);

        Assert.Equal(AppPalette.Pink.ToString(), viewModel.SelectedPaletteLabel);
        Assert.True(viewModel.IsPinkSelected);
        Assert.False(viewModel.IsBlueSelected);
        Assert.Equal(AppThemeMode.System, host.Services.Preferences.SelectedThemeMode);
        Assert.True(viewModel.IsSystemThemeModeSelected);
        Assert.Contains("automatically", viewModel.SelectedThemeModeDescription);
        Assert.Equal(host.Services.DatabasePath, viewModel.DatabasePath);
        Assert.Equal(Path.GetDirectoryName(host.Services.DatabasePath), viewModel.ExpectedDataFolder);
        Assert.Contains("settings.json", viewModel.ThemeStorageDescription);
        Assert.Contains("JSON is the complete", viewModel.StorageStatus);
        Assert.Contains("replaces every tracker", viewModel.ImportWarning);

        viewModel.SelectBlueCommand.Execute(null);
        Assert.True(viewModel.IsBlueSelected);
        Assert.False(viewModel.IsPinkSelected);
        Assert.Equal("Blue", viewModel.SelectedPaletteLabel);
        Assert.Equal("Selected: Blue", viewModel.SelectedPaletteDescription);

        viewModel.SelectPurpleCommand.Execute(null);
        Assert.True(viewModel.IsPurpleSelected);
        viewModel.SelectBeigeCommand.Execute(null);
        Assert.True(viewModel.IsBeigeSelected);
        viewModel.SelectPinkCommand.Execute(null);
        Assert.True(viewModel.IsPinkSelected);

        viewModel.SelectLightThemeModeCommand.Execute(null);
        Assert.True(viewModel.IsLightThemeModeSelected);
        Assert.Contains("Always use the light", viewModel.SelectedThemeModeDescription);
        viewModel.SelectDarkThemeModeCommand.Execute(null);
        Assert.True(viewModel.IsDarkThemeModeSelected);
        Assert.Contains("Always use the dark", viewModel.SelectedThemeModeDescription);
        viewModel.SelectSystemThemeModeCommand.Execute(null);
        Assert.True(viewModel.IsSystemThemeModeSelected);

        Assert.Throws<ArgumentException>(() => new SettingsViewModel(" ", host.Services.Preferences, host.Services.DataTransfer, store));
        Assert.Throws<ArgumentNullException>(() => new SettingsViewModel(host.Services.DatabasePath, null!, host.Services.DataTransfer, store));
        Assert.Throws<ArgumentNullException>(() => new SettingsViewModel(host.Services.DatabasePath, host.Services.Preferences, null!, store));
        Assert.Throws<ArgumentNullException>(() => new SettingsViewModel(host.Services.DatabasePath, host.Services.Preferences, host.Services.DataTransfer, null!));
    }

    [Fact]
    public void SettingsViewModel_ShouldExportJsonAndCsvAndReportStreamFailures()
    {
        using DesktopTestHost host = new();
        host.CreateTracker("Exported", ("Notes", FieldType.Text));
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            new TrackerStore(host.Services, (_, _) => { }));

        using MemoryStream json = new();
        viewModel.ExportJson(json);
        Assert.Equal("JSON backup exported successfully.", viewModel.StatusMessage);
        Assert.True(json.Length > 0);

        using MemoryStream csv = new();
        viewModel.ExportCsv(csv);
        Assert.Equal("CSV export created successfully.", viewModel.StatusMessage);
        Assert.True(csv.Length > 0);

        MemoryStream disposedJson = new();
        disposedJson.Dispose();
        viewModel.ExportJson(disposedJson);
        Assert.StartsWith("JSON export failed:", viewModel.StatusMessage);

        MemoryStream disposedCsv = new();
        disposedCsv.Dispose();
        viewModel.ExportCsv(disposedCsv);
        Assert.StartsWith("CSV export failed:", viewModel.StatusMessage);

        viewModel.ReportFileDialogError("File operation", new IOException("disk unavailable"));
        Assert.Equal("File operation could not be completed: disk unavailable", viewModel.StatusMessage);
        Assert.Throws<ArgumentNullException>(() => viewModel.ReportFileDialogError("Import", null!));
    }

    [Fact]
    public void SettingsViewModel_ShouldRequireConfirmationAndImportValidOrInvalidBackups()
    {
        byte[] backup;
        using (DesktopTestHost sourceHost = new())
        {
            var original = sourceHost.CreateTracker("Restored tracker", ("Notes", FieldType.Text));
            using MemoryStream exported = new();
            sourceHost.Services.DataTransfer.ExportJson(exported);
            backup = exported.ToArray();
            Assert.NotEqual(Guid.Empty, original.Id);
        }

        using DesktopTestHost destinationHost = new();
        destinationHost.CreateTracker("Replace me", ("Notes", FieldType.Text));
        TrackerStore store = new TrackerStore(destinationHost.Services, (_, _) => { });
        SettingsViewModel viewModel = new(
            destinationHost.Services.DatabasePath,
            destinationHost.Services.Preferences,
            destinationHost.Services.DataTransfer,
            store);

        using MemoryStream ignored = new(backup);
        viewModel.ImportJson(ignored);
        Assert.Single(store.Trackers);
        Assert.Equal("Replace me", store.Trackers[0].Name);

        viewModel.RequestImportCommand.Execute(null);
        Assert.True(viewModel.IsImportConfirmationVisible);
        viewModel.CancelImportCommand.Execute(null);
        Assert.False(viewModel.IsImportConfirmationVisible);

        viewModel.RequestImportCommand.Execute(null);
        using MemoryStream imported = new(backup);
        viewModel.ImportJson(imported);
        Assert.False(viewModel.IsImportConfirmationVisible);
        Assert.Equal("JSON backup restored successfully.", viewModel.StatusMessage);
        Assert.Single(store.Trackers);
        Assert.Equal("Restored tracker", store.Trackers[0].Name);

        viewModel.RequestImportCommand.Execute(null);
        using MemoryStream invalid = new(System.Text.Encoding.UTF8.GetBytes("not a backup"));
        viewModel.ImportJson(invalid);
        Assert.True(viewModel.IsImportConfirmationVisible);
        Assert.StartsWith("Import failed:", viewModel.StatusMessage);
    }

    [Fact]
    public void SettingsViewModel_ApplyThemeCommand_ShouldApplyAndPersistSelectedAppearance()
    {
        Application app = AvaloniaTestApplication.Instance;
        using DesktopTestHost host = new();
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            new TrackerStore(host.Services, (_, _) => { }));

        viewModel.SelectPurpleCommand.Execute(null);
        viewModel.SelectDarkThemeModeCommand.Execute(null);
        viewModel.ApplyThemeCommand.Execute(null);

        Assert.Equal(ThemeVariant.Dark, app.RequestedThemeVariant);
        Assert.Equal(AppPalette.Purple, host.Services.Preferences.SelectedPalette);
        Assert.Equal(AppThemeMode.Dark, host.Services.Preferences.SelectedThemeMode);
        Assert.Equal("Purple palette with dark appearance applied and saved.", viewModel.StatusMessage);
    }

    [Fact]
    public void MainWindowViewModel_ShouldNavigateOpenTrackersPinAndReturnFromDetails()
    {
        using DesktopTestHost host = new();
        host.CreateTracker("Navigation", ("Notes", FieldType.Text));
        MainWindowViewModel viewModel = new(host.Services);

        Assert.Same(viewModel.HomePage, viewModel.CurrentPage);
        Assert.True(viewModel.IsHomeActive);
        Assert.False(viewModel.IsTrackersActive);
        Assert.False(viewModel.IsSettingsActive);
        Assert.False(viewModel.HasPinnedTrackers);

        viewModel.ShowTrackersCommand.Execute(null);
        Assert.Same(viewModel.TrackersPage, viewModel.CurrentPage);
        Assert.True(viewModel.IsTrackersActive);
        Assert.Single(viewModel.TrackersPage.VisibleTrackers);

        TrackerItemViewModel item = viewModel.TrackersPage.VisibleTrackers[0];
        item.TogglePinCommand.Execute(null);
        Assert.True(viewModel.HasPinnedTrackers);
        Assert.Same(item, Assert.Single(viewModel.PinnedTrackers));

        item.OpenCommand.Execute(null);
        TrackerDetailViewModel details = Assert.IsType<TrackerDetailViewModel>(viewModel.CurrentPage);
        Assert.True(viewModel.IsTrackersActive);
        Assert.False(details.IsEditingEntry);

        item.LogEntryCommand.Execute(null);
        TrackerDetailViewModel entryDetails = Assert.IsType<TrackerDetailViewModel>(viewModel.CurrentPage);
        Assert.True(entryDetails.EntryFields.Count > 0);
        entryDetails.BackCommand.Execute(null);
        Assert.Same(viewModel.TrackersPage, viewModel.CurrentPage);

        viewModel.ShowSettingsCommand.Execute(null);
        Assert.Same(viewModel.SettingsPage, viewModel.CurrentPage);
        Assert.True(viewModel.IsSettingsActive);

        viewModel.ShowHomeCommand.Execute(null);
        Assert.Same(viewModel.HomePage, viewModel.CurrentPage);
        Assert.True(viewModel.IsHomeActive);

        Assert.Throws<ArgumentNullException>(() => new MainWindowViewModel(null!));
    }

    [Fact]
    public void MainWindowViewModel_ShouldDisposePreviousTrackerDetailOnNavigation()
    {
        using DesktopTestHost host = new();
        host.CreateTracker("Dispose", ("Notes", FieldType.Text));
        MainWindowViewModel viewModel = new(host.Services);
        viewModel.ShowTrackersCommand.Execute(null);
        TrackerItemViewModel tracker = viewModel.TrackersPage.VisibleTrackers[0];
        tracker.OpenCommand.Execute(null);
        TrackerDetailViewModel detail = Assert.IsType<TrackerDetailViewModel>(viewModel.CurrentPage);
        int propertyNotifications = 0;
        detail.PropertyChanged += (_, _) => propertyNotifications++;

        viewModel.ShowHomeCommand.Execute(null);
        propertyNotifications = 0;
        var archivedModel = Assert.Single(host.Services.GetAllTrackers.Execute());
        archivedModel.Archive();
        tracker.Update(archivedModel, []);

        Assert.Equal(0, propertyNotifications);
        Assert.Same(viewModel.HomePage, viewModel.CurrentPage);
    }


    [Fact]
    public void MainWindowViewModel_ShouldNotRaisePropertyChangedWhenCurrentPageIsUnchanged()
    {
        using DesktopTestHost host = new();
        MainWindowViewModel viewModel = new(host.Services);

        int currentPageNotifications = 0;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainWindowViewModel.CurrentPage))
            {
                currentPageNotifications++;
            }
        };

        viewModel.ShowHomeCommand.Execute(null);

        Assert.Same(viewModel.HomePage, viewModel.CurrentPage);
        Assert.Equal(0, currentPageNotifications);
    }

    [Fact]
    public void SettingsViewModel_ApplyThemeCommand_ShouldReportPreferenceSaveFailure()
    {
        Application app = AvaloniaTestApplication.Instance;
        using DesktopTestHost host = new();
        host.BlockPreferencesDirectory();

        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            new TrackerStore(host.Services, (_, _) => { }));

        viewModel.SelectPinkCommand.Execute(null);
        viewModel.SelectLightThemeModeCommand.Execute(null);
        viewModel.ApplyThemeCommand.Execute(null);

        Assert.Equal(ThemeVariant.Light, app.RequestedThemeVariant);
        Assert.StartsWith(
            "Theme applied, but its preference could not be saved:",
            viewModel.StatusMessage);
    }

    [Fact]
    public void SettingsViewModel_ShouldExposeTheExpectedDataFolder()
    {
        using DesktopTestHost host = new();
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            new TrackerStore(host.Services, (_, _) => { }));

        Assert.Equal(
            Path.GetDirectoryName(host.Services.DatabasePath),
            viewModel.ExpectedDataFolder);
    }

}
