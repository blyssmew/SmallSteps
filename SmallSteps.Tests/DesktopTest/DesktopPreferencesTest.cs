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

    public void Dispose()
    {
        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}
