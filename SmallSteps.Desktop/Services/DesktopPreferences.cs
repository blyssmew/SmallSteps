// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.Services;

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using SmallSteps.Desktop;

/// <summary>
/// Stores lightweight desktop preferences separately from tracker data.
/// </summary>
public sealed class DesktopPreferences
{
    private readonly string _settingsPath;

    public DesktopPreferences(string settingsPath)
    {
        if (string.IsNullOrWhiteSpace(settingsPath))
        {
            throw new ArgumentException("A settings file path is required.", nameof(settingsPath));
        }

        _settingsPath = Path.GetFullPath(settingsPath);
        SelectedPalette = LoadSelectedPalette();
    }

    public string SettingsPath => _settingsPath;

    public AppPalette SelectedPalette { get; private set; }

    public void SaveSelectedPalette(AppPalette palette)
    {
        if (!Enum.IsDefined(palette))
        {
            throw new ArgumentOutOfRangeException(nameof(palette));
        }

        string directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("The settings directory could not be determined.");

        Directory.CreateDirectory(directory);

        string temporaryPath = _settingsPath + ".tmp";
        string json = JsonSerializer.Serialize(
            new { theme = palette.ToString() },
            new JsonSerializerOptions { WriteIndented = true });

        try
        {
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporaryPath, _settingsPath, overwrite: true);
            SelectedPalette = palette;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private AppPalette LoadSelectedPalette()
    {
        if (!File.Exists(_settingsPath))
        {
            return AppPalette.Pink;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_settingsPath));
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("theme", out JsonElement themeElement)
                || themeElement.ValueKind != JsonValueKind.String)
            {
                return AppPalette.Pink;
            }

            string? themeName = themeElement.GetString();
            return Enum.TryParse(themeName, ignoreCase: true, out AppPalette palette)
                && Enum.IsDefined(palette)
                    ? palette
                    : AppPalette.Pink;
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or JsonException)
        {
            // A damaged or inaccessible preferences file must not prevent the app from starting.
            return AppPalette.Pink;
        }
    }
}
