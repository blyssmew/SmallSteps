// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

namespace SmallSteps.Desktop;

public enum AppPalette
{
    Blue,
    Pink,
    Beige,
    Purple
}

/// <summary>
/// Controls whether SmallSteps follows the operating system or forces a theme variant.
/// </summary>
public enum AppThemeMode
{
    System,
    Light,
    Dark
}

public static class PaletteManager
{
    private static readonly ConditionalWeakTable<Avalonia.Application, ResourceInclude> ActivePalettes = new();

    private static readonly Dictionary<AppPalette, Uri> Palettes = new()
    {
        [AppPalette.Blue] = new("avares://SmallSteps.Desktop/Styles/Themes/Blue.axaml"),
        [AppPalette.Pink] = new("avares://SmallSteps.Desktop/Styles/Themes/Pink.axaml"),
        [AppPalette.Beige] = new("avares://SmallSteps.Desktop/Styles/Themes/Beige.axaml"),
        [AppPalette.Purple] = new("avares://SmallSteps.Desktop/Styles/Themes/Purple.axaml")
    };

    /// <summary>
    /// Applies a palette and an appearance mode independently.
    /// The palette dictionaries already provide both Light and Dark resources;
    /// Avalonia selects the matching dictionary using RequestedThemeVariant.
    /// </summary>
    public static void SetAppearance(
        Avalonia.Application app,
        AppPalette palette,
        AppThemeMode themeMode)
    {
        ArgumentNullException.ThrowIfNull(app);

        ThemeVariant requestedVariant = themeMode switch
        {
            AppThemeMode.System => ThemeVariant.Default,
            AppThemeMode.Light => ThemeVariant.Light,
            AppThemeMode.Dark => ThemeVariant.Dark,
            _ => throw new ArgumentOutOfRangeException(nameof(themeMode))
        };

        SetPalette(app, palette);
        app.RequestedThemeVariant = requestedVariant;
    }

    public static void SetAppearance(AppPalette palette, AppThemeMode themeMode)
    {
        Avalonia.Application app = Avalonia.Application.Current
            ?? throw new InvalidOperationException("The application has not been initialized.");

        SetAppearance(app, palette, themeMode);
    }

    public static void SetPalette(Avalonia.Application app, AppPalette palette)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!Palettes.TryGetValue(palette, out var source))
        {
            throw new ArgumentOutOfRangeException(nameof(palette));
        }

        if (ActivePalettes.TryGetValue(app, out ResourceInclude? activePalette))
        {
            app.Resources.MergedDictionaries.Remove(activePalette);
        }

        ResourceInclude paletteInclude = new(source)
        {
            Source = source
        };

        app.Resources.MergedDictionaries.Add(paletteInclude);
        ActivePalettes.Remove(app);
        ActivePalettes.Add(app, paletteInclude);
    }

    public static void SetPalette(AppPalette palette)
    {
        Avalonia.Application app = Avalonia.Application.Current
            ?? throw new InvalidOperationException("The application has not been initialized.");

        SetPalette(app, palette);
    }
}
