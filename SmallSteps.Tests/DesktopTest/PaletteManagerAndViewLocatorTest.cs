
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using SmallSteps.Desktop;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Desktop.Views;
using SmallSteps.Desktop.Services;
using Microsoft.Data.Sqlite;


public sealed class PaletteManagerAndViewLocatorTest
{
    [Fact]
    public void SetPalette_ShouldReplacePreviousPaletteAndRejectInvalidValues()
    {
        Application app = AvaloniaTestApplication.Instance;

        PaletteManager.SetPalette(app, AppPalette.Blue);
        Assert.Single(app.Resources.MergedDictionaries);

        PaletteManager.SetPalette(app, AppPalette.Pink);
        Assert.Single(app.Resources.MergedDictionaries);

        PaletteManager.SetPalette(app, AppPalette.Beige);
        Assert.Single(app.Resources.MergedDictionaries);

        PaletteManager.SetPalette(app, AppPalette.Purple);
        Assert.Single(app.Resources.MergedDictionaries);

        Assert.Throws<ArgumentNullException>(() => PaletteManager.SetPalette(null!, AppPalette.Blue));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaletteManager.SetPalette(app, (AppPalette)999));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SetAppearance_ShouldApplyPaletteAndRequestedThemeVariant(int modeValue)
    {
        AppThemeMode mode = (AppThemeMode)modeValue;
        Application app = AvaloniaTestApplication.Instance;

        PaletteManager.SetAppearance(app, AppPalette.Purple, mode);

        Assert.Single(app.Resources.MergedDictionaries);
        Assert.Equal(
            mode switch
            {
                AppThemeMode.System => ThemeVariant.Default,
                AppThemeMode.Light => ThemeVariant.Light,
                AppThemeMode.Dark => ThemeVariant.Dark,
                _ => throw new ArgumentOutOfRangeException(nameof(mode))
            },
            app.RequestedThemeVariant);
    }

    [Fact]
    public void SetAppearance_ShouldRejectNullApplicationAndUnknownThemeMode()
    {
        Application app = AvaloniaTestApplication.Instance;

        Assert.Throws<ArgumentNullException>(() => PaletteManager.SetAppearance(null!, AppPalette.Blue, AppThemeMode.System));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaletteManager.SetAppearance(app, AppPalette.Blue, (AppThemeMode)999));
    }

    [Fact]
    public void StaticPaletteMethods_ShouldUseTheInitializedApplication()
    {
        Application app = AvaloniaTestApplication.Instance;

        PaletteManager.SetPalette(AppPalette.Blue);
        Assert.Single(app.Resources.MergedDictionaries);

        PaletteManager.SetAppearance(AppPalette.Purple, AppThemeMode.Dark);
        Assert.Single(app.Resources.MergedDictionaries);
        Assert.Equal(ThemeVariant.Dark, app.RequestedThemeVariant);
    }

    [Fact]
    public void ViewLocator_ShouldMatchViewModelsAndHandleNullAndUnknownViews()
    {
        ViewLocator locator = new();
        Assert.True(locator.Match(new TestViewModel()));
        Assert.False(locator.Match(new object()));
        Assert.False(locator.Match(null));
        Assert.Null(locator.Build(null));

        Control result = Assert.IsAssignableFrom<Control>(locator.Build(new TestViewModel()));
        TextBlock fallback = Assert.IsType<TextBlock>(result);
        Assert.StartsWith("Not Found:", fallback.Text);
    }
    [Fact]
    public void ViewLocator_ShouldCreateTheMatchingView()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new(host.Services, (_, _) => { });
        ViewLocator locator = new();

        Control result = Assert.IsAssignableFrom<Control>(
            locator.Build(new HomeViewModel(store)));

        Assert.IsType<HomeView>(result);
    }

    [Fact]
    public void DesktopServices_ShouldCreateDefaultGraphAtLocalApplicationData()
    {
        string root = Path.Combine(Path.GetTempPath(), "SmallSteps.DesktopServices", Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Throws<ArgumentException>(() => DesktopServices.CreateDefault(string.Empty));
            DesktopServices services = DesktopServices.CreateDefault(root);

            Assert.EndsWith(
                Path.Combine("SmallSteps", "smallsteps.db"),
                services.DatabasePath);
            Assert.Equal(
                Path.Combine(root, "SmallSteps", "settings.json"),
                services.Preferences.SettingsPath);
            Assert.NotNull(services.CreateTracker);
            Assert.NotNull(services.GetAllTrackers);
            Assert.NotNull(services.UpdateTrackerDetails);
            Assert.NotNull(services.DeleteTracker);
            Assert.NotNull(services.ArchiveTracker);
            Assert.NotNull(services.RestoreTracker);
            Assert.NotNull(services.AddEntry);
            Assert.NotNull(services.GetTrackerHistory);
            Assert.NotNull(services.UpdateEntry);
            Assert.NotNull(services.DeleteEntry);
            Assert.NotNull(services.DataTransfer);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void DesktopProgram_ShouldBuildAvaloniaApp()
    {
        AppBuilder appBuilder = Program.BuildAvaloniaApp();
        Assert.NotNull(appBuilder);
    }

    private sealed class TestViewModel : ViewModelBase
    {
    }


}
