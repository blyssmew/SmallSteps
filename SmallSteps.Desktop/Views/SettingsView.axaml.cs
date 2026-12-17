// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SmallSteps.Desktop.ViewModels;

namespace SmallSteps.Desktop.Views;

public partial class SettingsView : UserControl
{
    public IStorageProvider? StorageProviderOverride { get; set; }

    public SettingsView()
    {
        InitializeComponent();
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    private async void ExportJson_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SettingsViewModel? viewModel = DataContext as SettingsViewModel;
        IStorageProvider? storage = StorageProviderOverride
            ?? TopLevel.GetTopLevel(this)?.StorageProvider;
        if (viewModel is null || storage is null)
        {
            return;
        }

        await ExportJsonAsync(viewModel, storage);
    }

    public async Task ExportJsonAsync(SettingsViewModel viewModel, IStorageProvider storage)
    {
        try
        {
            IStorageFile? file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export SmallSteps JSON backup",
                SuggestedFileName = $"SmallSteps-Backup-{DateTime.Now:yyyy-MM-dd}.json",
                DefaultExtension = "json",
                FileTypeChoices =
                [
                    new FilePickerFileType("SmallSteps JSON backup")
                    {
                        Patterns = ["*.json"]
                    }
                ]
            });

            if (file is null)
            {
                return;
            }

            using (file)
            {
                await using Stream stream = await file.OpenWriteAsync();
                viewModel.ExportJson(stream);
            }
        }
        catch (Exception exception)
        {
            viewModel.ReportFileDialogError("JSON export", exception);
        }
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    private async void ExportCsv_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SettingsViewModel? viewModel = DataContext as SettingsViewModel;
        IStorageProvider? storage = StorageProviderOverride
            ?? TopLevel.GetTopLevel(this)?.StorageProvider;
        if (viewModel is null || storage is null)
        {
            return;
        }

        await ExportCsvAsync(viewModel, storage);
    }

    public async Task ExportCsvAsync(SettingsViewModel viewModel, IStorageProvider storage)
    {
        try
        {
            IStorageFile? file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export SmallSteps CSV data",
                SuggestedFileName = $"SmallSteps-Export-{DateTime.Now:yyyy-MM-dd}.csv",
                DefaultExtension = "csv",
                FileTypeChoices =
                [
                    new FilePickerFileType("CSV spreadsheet")
                    {
                        Patterns = ["*.csv"]
                    }
                ]
            });

            if (file is null)
            {
                return;
            }

            using (file)
            {
                await using Stream stream = await file.OpenWriteAsync();
                viewModel.ExportCsv(stream);
            }
        }
        catch (Exception exception)
        {
            viewModel.ReportFileDialogError("CSV export", exception);
        }
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    private async void ImportJson_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SettingsViewModel? viewModel = DataContext as SettingsViewModel;
        IStorageProvider? storage = StorageProviderOverride
            ?? TopLevel.GetTopLevel(this)?.StorageProvider;
        if (viewModel is null || storage is null || !viewModel.IsImportConfirmationVisible)
        {
            return;
        }

        await ImportJsonAsync(viewModel, storage);
    }

    public async Task ImportJsonAsync(SettingsViewModel viewModel, IStorageProvider storage)
    {
        try
        {
            IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose a SmallSteps JSON backup",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("SmallSteps JSON backup")
                    {
                        Patterns = ["*.json"]
                    }
                ]
            });

            if (files.Count == 0)
            {
                return;
            }

            using IStorageFile selectedFile = files[0];
            await using Stream stream = await selectedFile.OpenReadAsync();
            viewModel.ImportJson(stream);
        }
        catch (Exception exception)
        {
            viewModel.ReportFileDialogError("JSON import", exception);
        }
    }
}
