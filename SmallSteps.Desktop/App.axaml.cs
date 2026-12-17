// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using Avalonia;
using System;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SmallSteps.Desktop.Services;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Desktop.Views;

namespace SmallSteps.Desktop;

public partial class App : Avalonia.Application
{
    public Func<DesktopServices> ServicesFactory { get; set; } = DesktopServices.CreateDefault;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            DesktopServices services = ServicesFactory();

            PaletteManager.SetAppearance(
                this,
                services.Preferences.SelectedPalette,
                services.Preferences.SelectedThemeMode);

            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(services)
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
