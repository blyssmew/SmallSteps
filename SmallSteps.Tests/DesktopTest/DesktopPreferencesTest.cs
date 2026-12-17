// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.IO;
using SmallSteps.Desktop;
using SmallSteps.Desktop.Services;

public sealed class DesktopPreferencesTest : IDisposable
{
    private readonly string _directoryPath;
    private readonly string _settingsPath;

    public DesktopPreferencesTest()
    {
        _directoryPath = Path.Combine(
            Path.GetTempPath(),
            "SmallSteps.Tests",
            Guid.NewGuid().ToString("N"));
        _settingsPath = Path.Combine(_directoryPath, "settings.json");
    }

    [Fact]
    public void Constructor_ShouldDefaultToPinkWhenSettingsDoNotExist()
    {
        DesktopPreferences preferences = new(_settingsPath);

        Assert.Equal(AppPalette.Pink, preferences.SelectedPalette);
        Assert.False(File.Exists(_settingsPath));
    }

    [Fact]
    public void SaveSelectedPalette_ShouldPersistTheChoiceAcrossInstances()
    {
        DesktopPreferences preferences = new(_settingsPath);

        preferences.SaveSelectedPalette(AppPalette.Purple);

        DesktopPreferences reloaded = new(_settingsPath);

        Assert.Equal(AppPalette.Purple, reloaded.SelectedPalette);
        Assert.Contains("\"theme\": \"Purple\"", File.ReadAllText(_settingsPath));
    }

    [Fact]
    public void Constructor_ShouldFallbackToPinkWhenSettingsAreMalformed()
    {
        Directory.CreateDirectory(_directoryPath);
        File.WriteAllText(_settingsPath, "{ invalid json");

        DesktopPreferences preferences = new(_settingsPath);

        Assert.Equal(AppPalette.Pink, preferences.SelectedPalette);
    }

    [Fact]
    public void Constructor_ShouldFallbackToPinkWhenThemeNameIsUnknown()
    {
        Directory.CreateDirectory(_directoryPath);
        File.WriteAllText(_settingsPath, "{ \"theme\": \"Neon\" }");

        DesktopPreferences preferences = new(_settingsPath);

        Assert.Equal(AppPalette.Pink, preferences.SelectedPalette);
    }


    [Fact]
    public void Constructor_ShouldReadLegacyNumericThemeValues()
    {
        Directory.CreateDirectory(_directoryPath);
        File.WriteAllText(_settingsPath, "{ \"theme\": 3 }");

        DesktopPreferences preferences = new(_settingsPath);

        Assert.Equal(AppPalette.Purple, preferences.SelectedPalette);
    }

    [Fact]
    public void SetTrackerPinned_ShouldPersistPinnedTrackerAcrossInstances()
    {
        Guid trackerId = Guid.NewGuid();
        DesktopPreferences preferences = new(_settingsPath);

        preferences.SetTrackerPinned(trackerId, isPinned: true);

        DesktopPreferences reloaded = new(_settingsPath);

        Assert.True(reloaded.IsTrackerPinned(trackerId));
        Assert.Contains(trackerId, reloaded.PinnedTrackerIds);
    }

    [Fact]
    public void SavingTheme_ShouldPreservePinnedTrackerIds()
    {
        Guid trackerId = Guid.NewGuid();
        DesktopPreferences preferences = new(_settingsPath);
        preferences.SetTrackerPinned(trackerId, isPinned: true);

        preferences.SaveSelectedPalette(AppPalette.Beige);

        DesktopPreferences reloaded = new(_settingsPath);
        Assert.Equal(AppPalette.Beige, reloaded.SelectedPalette);
        Assert.True(reloaded.IsTrackerPinned(trackerId));
    }

    [Fact]
    public void RemovePinnedTrackersExcept_ShouldRemoveOnlyMissingTrackers()
    {
        Guid existingId = Guid.NewGuid();
        Guid deletedId = Guid.NewGuid();
        DesktopPreferences preferences = new(_settingsPath);
        preferences.SetTrackerPinned(existingId, isPinned: true);
        preferences.SetTrackerPinned(deletedId, isPinned: true);

        preferences.RemovePinnedTrackersExcept([existingId]);

        DesktopPreferences reloaded = new(_settingsPath);
        Assert.True(reloaded.IsTrackerPinned(existingId));
        Assert.False(reloaded.IsTrackerPinned(deletedId));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}
