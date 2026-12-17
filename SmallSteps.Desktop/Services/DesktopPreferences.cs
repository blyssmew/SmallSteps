// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.Services;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmallSteps.Desktop;

/// <summary>
/// Stores lightweight desktop preferences separately from tracker data.
/// </summary>
public sealed class DesktopPreferences
{
    private readonly string _settingsPath;
    private readonly HashSet<Guid> _pinnedTrackerIds;

    public DesktopPreferences(string settingsPath)
    {
        if (string.IsNullOrWhiteSpace(settingsPath))
        {
            throw new ArgumentException("A settings file path is required.", nameof(settingsPath));
        }

        _settingsPath = Path.GetFullPath(settingsPath);
        SettingsDocument settings = LoadSettings();
        SelectedPalette = settings.Theme;
        SelectedThemeMode = settings.ThemeMode;
        _pinnedTrackerIds = settings.PinnedTrackerIds;
    }

    public string SettingsPath => _settingsPath;

    public AppPalette SelectedPalette { get; private set; }

    public AppThemeMode SelectedThemeMode { get; private set; }

    public IReadOnlyCollection<Guid> PinnedTrackerIds => _pinnedTrackerIds.ToArray();

    public bool IsTrackerPinned(Guid trackerId) => _pinnedTrackerIds.Contains(trackerId);

    public void SaveSelectedPalette(AppPalette palette)
    {
        SaveSelectedAppearance(palette, SelectedThemeMode);
    }

    public void SaveSelectedThemeMode(AppThemeMode themeMode)
    {
        SaveSelectedAppearance(SelectedPalette, themeMode);
    }

    public void SaveSelectedAppearance(AppPalette palette, AppThemeMode themeMode)
    {
        if (!Enum.IsDefined(palette))
        {
            throw new ArgumentOutOfRangeException(nameof(palette));
        }

        if (!Enum.IsDefined(themeMode))
        {
            throw new ArgumentOutOfRangeException(nameof(themeMode));
        }

        AppPalette previousPalette = SelectedPalette;
        AppThemeMode previousThemeMode = SelectedThemeMode;
        SelectedPalette = palette;
        SelectedThemeMode = themeMode;

        try
        {
            SaveSettings();
        }
        catch
        {
            SelectedPalette = previousPalette;
            SelectedThemeMode = previousThemeMode;
            throw;
        }
    }

    public void SetTrackerPinned(Guid trackerId, bool isPinned)
    {
        if (trackerId == Guid.Empty)
        {
            throw new ArgumentException("A valid tracker identifier is required.", nameof(trackerId));
        }

        bool changed = isPinned
            ? _pinnedTrackerIds.Add(trackerId)
            : _pinnedTrackerIds.Remove(trackerId);

        if (!changed)
        {
            return;
        }

        try
        {
            SaveSettings();
        }
        catch
        {
            if (isPinned)
            {
                _pinnedTrackerIds.Remove(trackerId);
            }
            else
            {
                _pinnedTrackerIds.Add(trackerId);
            }

            throw;
        }
    }

    public void RemovePinnedTrackersExcept(IEnumerable<Guid> existingTrackerIds)
    {
        ArgumentNullException.ThrowIfNull(existingTrackerIds);

        HashSet<Guid> existingIds = existingTrackerIds.ToHashSet();
        Guid[] staleIds = _pinnedTrackerIds.Where(id => !existingIds.Contains(id)).ToArray();

        if (staleIds.Length == 0)
        {
            return;
        }

        foreach (Guid staleId in staleIds)
        {
            _pinnedTrackerIds.Remove(staleId);
        }

        try
        {
            SaveSettings();
        }
        catch
        {
            foreach (Guid staleId in staleIds)
            {
                _pinnedTrackerIds.Add(staleId);
            }

            throw;
        }
    }

    private void SaveSettings()
    {
        string directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("The settings directory could not be determined.");

        Directory.CreateDirectory(directory);

        string temporaryPath = _settingsPath + ".tmp";
        SettingsDocument document = new()
        {
            Theme = SelectedPalette,
            ThemeMode = SelectedThemeMode,
            PinnedTrackerIds = new HashSet<Guid>(_pinnedTrackerIds)
        };

        JsonSerializerOptions jsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        jsonOptions.Converters.Add(new JsonStringEnumConverter());

        string json = JsonSerializer.Serialize(document, jsonOptions);

        try
        {
            File.WriteAllText(
                temporaryPath,
                json,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private SettingsDocument LoadSettings()
    {
        if (!File.Exists(_settingsPath))
        {
            return new SettingsDocument();
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_settingsPath));
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return new SettingsDocument();
            }

            AppPalette palette = AppPalette.Pink;
            if (root.TryGetProperty("theme", out JsonElement themeElement))
            {
                if (themeElement.ValueKind == JsonValueKind.String)
                {
                    string? themeName = themeElement.GetString();
                    if (Enum.TryParse(themeName, ignoreCase: true, out AppPalette parsedPalette)
                        && Enum.IsDefined(parsedPalette))
                    {
                        palette = parsedPalette;
                    }
                }
                else if (themeElement.ValueKind == JsonValueKind.Number
                    && themeElement.TryGetInt32(out int numericPalette)
                    && Enum.IsDefined(typeof(AppPalette), numericPalette))
                {
                    // Also accept numeric theme values written by older settings serializers.
                    palette = (AppPalette)numericPalette;
                }
            }

            AppThemeMode themeMode = AppThemeMode.System;
            if (root.TryGetProperty("themeMode", out JsonElement themeModeElement))
            {
                if (themeModeElement.ValueKind == JsonValueKind.String)
                {
                    string? themeModeName = themeModeElement.GetString();
                    if (Enum.TryParse(themeModeName, ignoreCase: true, out AppThemeMode parsedMode)
                        && Enum.IsDefined(parsedMode))
                    {
                        themeMode = parsedMode;
                    }
                }
                else if (themeModeElement.ValueKind == JsonValueKind.Number
                    && themeModeElement.TryGetInt32(out int numericThemeMode)
                    && Enum.IsDefined(typeof(AppThemeMode), numericThemeMode))
                {
                    themeMode = (AppThemeMode)numericThemeMode;
                }
            }

            HashSet<Guid> pinnedIds = [];
            if (root.TryGetProperty("pinnedTrackerIds", out JsonElement pinnedElement)
                && pinnedElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement element in pinnedElement.EnumerateArray())
                {
                    if (element.ValueKind == JsonValueKind.String
                        && Guid.TryParse(element.GetString(), out Guid trackerId)
                        && trackerId != Guid.Empty)
                    {
                        pinnedIds.Add(trackerId);
                    }
                }
            }

            return new SettingsDocument
            {
                Theme = palette,
                ThemeMode = themeMode,
                PinnedTrackerIds = pinnedIds
            };
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or JsonException)
        {
            // Damaged preferences must not prevent the application from starting.
            return new SettingsDocument();
        }
    }

    private sealed class SettingsDocument
    {
        public AppPalette Theme { get; set; } = AppPalette.Pink;
        public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
        public HashSet<Guid> PinnedTrackerIds { get; set; } = [];
    }
}
