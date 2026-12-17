// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.IO;
using SmallSteps.Desktop;
using SmallSteps.Desktop.Services;

public sealed class DesktopPreferencesEdgeCasesTest : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SmallSteps.PreferenceEdges", Guid.NewGuid().ToString("N"));


    [Fact]
    public void Constructor_ShouldRejectMissingSettingsPath()
    {
        Assert.Throws<ArgumentException>(() => new DesktopPreferences(null!));
        Assert.Throws<ArgumentException>(() => new DesktopPreferences(string.Empty));
        Assert.Throws<ArgumentException>(() => new DesktopPreferences("   "));
    }

    [Fact]
    public void Constructor_ShouldHandleNonObjectSettingsAndInvalidPropertyTypes()
    {
        Directory.CreateDirectory(_root);
        string settings = Path.Combine(_root, "settings.json");
        File.WriteAllText(settings, "[]");
        DesktopPreferences nonObject = new(settings);
        Assert.Equal(AppPalette.Pink, nonObject.SelectedPalette);
        Assert.Equal(AppThemeMode.System, nonObject.SelectedThemeMode);

        File.WriteAllText(settings,
            "{\"theme\":true,\"themeMode\":[],\"pinnedTrackerIds\":[null,12,\"invalid-guid\",\"00000000-0000-0000-0000-000000000000\"]}");
        DesktopPreferences invalidValues = new(settings);
        Assert.Equal(AppPalette.Pink, invalidValues.SelectedPalette);
        Assert.Equal(AppThemeMode.System, invalidValues.SelectedThemeMode);
        Assert.Empty(invalidValues.PinnedTrackerIds);
    }

    [Fact]
    public void Constructor_ShouldReadNumericThemeModeAndIgnoreInvalidPinnedIdentifiers()
    {
        Directory.CreateDirectory(_root);
        string settings = Path.Combine(_root, "settings.json");
        Guid pinnedId = Guid.NewGuid();
        File.WriteAllText(settings,
            $$"""{"theme":3,"themeMode":2,"pinnedTrackerIds":["{{pinnedId:D}}","bad","00000000-0000-0000-0000-000000000000"]}""");

        DesktopPreferences preferences = new(settings);
        Assert.Equal(AppPalette.Purple, preferences.SelectedPalette);
        Assert.Equal(AppThemeMode.Dark, preferences.SelectedThemeMode);
        Assert.True(preferences.IsTrackerPinned(pinnedId));
        Assert.Single(preferences.PinnedTrackerIds);
    }

    [Fact]
    public void SaveOperations_ShouldRejectInvalidEnumsAndEmptyTrackerId()
    {
        DesktopPreferences preferences = new(Path.Combine(_root, "settings.json"));

        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.SaveSelectedPalette((AppPalette)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.SaveSelectedThemeMode((AppThemeMode)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.SaveSelectedAppearance((AppPalette)999, AppThemeMode.System));
        Assert.Throws<ArgumentException>(() => preferences.SetTrackerPinned(Guid.Empty, true));
        Assert.Throws<ArgumentNullException>(() => preferences.RemovePinnedTrackersExcept(null!));
    }

    [Fact]
    public void Pinning_ShouldBeIdempotentAndUnpinOnlyExistingIdentifiers()
    {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        DesktopPreferences preferences = new(Path.Combine(_root, "settings.json"));

        preferences.SetTrackerPinned(first, true);
        preferences.SetTrackerPinned(first, true);
        preferences.SetTrackerPinned(second, true);
        preferences.SetTrackerPinned(Guid.NewGuid(), false);
        Assert.Equal(2, preferences.PinnedTrackerIds.Count);

        preferences.SetTrackerPinned(first, false);
        preferences.SetTrackerPinned(first, false);
        Assert.False(preferences.IsTrackerPinned(first));
        Assert.True(preferences.IsTrackerPinned(second));
        Assert.Single(preferences.PinnedTrackerIds);
    }

    [Fact]
    public void FailedPreferenceWrites_ShouldRollbackAppearanceAndPinChanges()
    {
        string blockingFile = Path.Combine(_root, "not-a-directory");
        Directory.CreateDirectory(_root);
        File.WriteAllText(blockingFile, "file");
        string impossibleSettingsPath = Path.Combine(blockingFile, "settings.json");
        DesktopPreferences preferences = new(impossibleSettingsPath);
        Guid trackerId = Guid.NewGuid();

        Assert.ThrowsAny<IOException>(() => preferences.SaveSelectedAppearance(AppPalette.Blue, AppThemeMode.Dark));
        Assert.Equal(AppPalette.Pink, preferences.SelectedPalette);
        Assert.Equal(AppThemeMode.System, preferences.SelectedThemeMode);

        Assert.ThrowsAny<IOException>(() => preferences.SetTrackerPinned(trackerId, true));
        Assert.False(preferences.IsTrackerPinned(trackerId));

        string validSettingsPath = Path.Combine(_root, "valid", "settings.json");
        DesktopPreferences withPin = new(validSettingsPath);
        Guid stale = Guid.NewGuid();
        withPin.SetTrackerPinned(stale, true);
        string tempPath = validSettingsPath + ".tmp";
        Directory.CreateDirectory(tempPath);

        Exception? unpinFailure = Record.Exception(() => withPin.SetTrackerPinned(stale, false));
        Assert.NotNull(unpinFailure);
        Assert.True(unpinFailure is IOException or UnauthorizedAccessException);
        Assert.True(withPin.IsTrackerPinned(stale));

        Exception? cleanupFailure = Record.Exception(
            () => withPin.RemovePinnedTrackersExcept(Array.Empty<Guid>()));
        Assert.NotNull(cleanupFailure);
        Assert.True(cleanupFailure is IOException or UnauthorizedAccessException);
        Assert.True(withPin.IsTrackerPinned(stale));
    }


    [Fact]
    public void RemovePinnedTrackersExcept_ShouldNotWriteWhenNoStaleIdsExist()
    {
        DesktopPreferences preferences = new(Path.Combine(_root, "settings.json"));
        Guid existing = Guid.NewGuid();
        preferences.SetTrackerPinned(existing, true);
        string originalJson = File.ReadAllText(preferences.SettingsPath);

        preferences.RemovePinnedTrackersExcept([existing]);

        Assert.Equal(originalJson, File.ReadAllText(preferences.SettingsPath));
        Assert.True(preferences.IsTrackerPinned(existing));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
