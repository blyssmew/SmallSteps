// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using SmallSteps.Desktop;
using SmallSteps.Desktop.ViewModels;
using SmallSteps.Desktop.Views;
using SmallSteps.Domain.Fields;

[CollectionDefinition("Avalonia", DisableParallelization = true)]
public sealed class AvaloniaCollectionDefinition
{
}

[Collection("Avalonia")]
public sealed class AxamlCodeBehindTest
{
    [Fact]
    public void App_ShouldInitializeAndConfigureDesktopLifetime()
    {
        _ = AvaloniaTestApplication.Instance;
        using DesktopTestHost host = new();

        App app = new();
        app.Initialize();
        app.ServicesFactory = () => host.Services;

        app.OnFrameworkInitializationCompleted();

        ClassicDesktopStyleApplicationLifetime lifetime = new();
        app.ApplicationLifetime = lifetime;
        app.OnFrameworkInitializationCompleted();

        Assert.IsType<MainWindow>(lifetime.MainWindow);
        Assert.IsType<MainWindowViewModel>(lifetime.MainWindow!.DataContext);
    }

    [Fact]
    public void Constructors_ShouldInitializeEveryAxamlCodeBehindView()
    {
        _ = AvaloniaTestApplication.Instance;

        Assert.NotNull(new HomeView());
        Assert.NotNull(new TrackersView());
        Assert.NotNull(new SettingsView());
        Assert.NotNull(new TrackerDetailView());
        Assert.NotNull(new MainWindow());
    }

    [Fact]
    public async Task SettingsView_ShouldExportJsonCsvAndImportBackups()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new(host.Services, (_, _) => { });
        host.CreateTracker("Backup", ("Notes", FieldType.Text));
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            store);
        SettingsView view = new();

        using MemoryStream jsonStream = new();
        IStorageProvider jsonProvider = StorageProviderProxy.Create(
            (IStorageFile? file) => StorageFileProxy.Create(jsonStream),
            null);
        view.StorageProviderOverride = jsonProvider;
        await view.ExportJsonAsync(viewModel, jsonProvider);
        Assert.Equal("JSON backup exported successfully.", viewModel.StatusMessage);

        using MemoryStream csvStream = new();
        IStorageProvider csvProvider = StorageProviderProxy.Create(
            (IStorageFile? file) => StorageFileProxy.Create(csvStream),
            null);
        view.StorageProviderOverride = csvProvider;
        await view.ExportCsvAsync(viewModel, csvProvider);
        Assert.Equal("CSV export created successfully.", viewModel.StatusMessage);

        using MemoryStream validBackup = new();
        host.Services.DataTransfer.ExportJson(validBackup);
        validBackup.Position = 0;
        IStorageProvider importProvider = StorageProviderProxy.Create(
            null,
            (IReadOnlyList<IStorageFile>? files) => [StorageFileProxy.Create(validBackup)]);

        viewModel.RequestImportCommand.Execute(null);
        view.StorageProviderOverride = importProvider;
        await view.ImportJsonAsync(viewModel, importProvider);
        Assert.Equal("JSON backup restored successfully.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task SettingsView_ShouldHandleCancellationAndPickerFailures()
    {
        using DesktopTestHost host = new();
        TrackerStore store = new(host.Services, (_, _) => { });
        SettingsViewModel viewModel = new(
            host.Services.DatabasePath,
            host.Services.Preferences,
            host.Services.DataTransfer,
            store);
        SettingsView view = new();

        IStorageProvider cancelled = StorageProviderProxy.Create(
            (IStorageFile? file) => null,
            (IReadOnlyList<IStorageFile>? files) => Array.Empty<IStorageFile>());

        await view.ExportJsonAsync(viewModel, cancelled);
        await view.ExportCsvAsync(viewModel, cancelled);
        viewModel.RequestImportCommand.Execute(null);
        await view.ImportJsonAsync(viewModel, cancelled);
        Assert.False(viewModel.StatusMessage.StartsWith("Exception:", StringComparison.Ordinal));

        IStorageProvider throwing = StorageProviderProxy.Create(
            (IStorageFile? file) => throw new IOException("picker unavailable"),
            (IReadOnlyList<IStorageFile>? files) => throw new IOException("picker unavailable"));

        await view.ExportJsonAsync(viewModel, throwing);
        Assert.StartsWith("JSON export could not be completed", viewModel.StatusMessage);

        await view.ExportCsvAsync(viewModel, throwing);
        Assert.StartsWith("CSV export could not be completed", viewModel.StatusMessage);

        viewModel.RequestImportCommand.Execute(null);
        await view.ImportJsonAsync(viewModel, throwing);
        Assert.StartsWith("JSON import could not be completed", viewModel.StatusMessage);
    }

    private class StorageFileProxy : DispatchProxy
    {
        private Stream _stream = Stream.Null;

        public static IStorageFile Create(Stream stream)
        {
            IStorageFile storageFile = Create<IStorageFile, StorageFileProxy>();
            ((StorageFileProxy)(object)storageFile)._stream = stream;
            return storageFile;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IStorageFile.OpenWriteAsync))
            {
                return Task.FromResult<Stream>(_stream);
            }

            if (targetMethod?.Name == nameof(IStorageFile.OpenReadAsync))
            {
                _stream.Position = 0;
                return Task.FromResult<Stream>(_stream);
            }

            if (targetMethod?.Name == "Dispose")
            {
                return null;
            }

            return targetMethod?.ReturnType switch
            {
                { } type when type == typeof(Uri) => new Uri("file:///SmallSteps-Test"),
                { } type when type == typeof(string) => string.Empty,
                { } type when type == typeof(bool) => false,
                { } type when type == typeof(Task) => Task.CompletedTask,
                _ => null
            };
        }
    }

    private class StorageProviderProxy : DispatchProxy
    {
        private Func<IStorageFile?, IStorageFile?>? _saveFile;
        private Func<IReadOnlyList<IStorageFile>?, IReadOnlyList<IStorageFile>>? _openFiles;

        public static IStorageProvider Create(
            Func<IStorageFile?, IStorageFile?>? saveFile,
            Func<IReadOnlyList<IStorageFile>?, IReadOnlyList<IStorageFile>>? openFiles)
        {
            IStorageProvider provider = Create<IStorageProvider, StorageProviderProxy>();
            StorageProviderProxy proxy = (StorageProviderProxy)(object)provider;
            proxy._saveFile = saveFile;
            proxy._openFiles = openFiles;
            return provider;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "get_CanOpen")
            {
                return true;
            }

            if (targetMethod?.Name == "get_CanSave")
            {
                return true;
            }

            if (targetMethod?.Name == nameof(IStorageProvider.SaveFilePickerAsync))
            {
                if (_saveFile is null)
                {
                    return Task.FromResult<IStorageFile?>(null);
                }

                IStorageFile? file = _saveFile(null);
                return Task.FromResult(file);
            }

            if (targetMethod?.Name == nameof(IStorageProvider.OpenFilePickerAsync))
            {
                IReadOnlyList<IStorageFile>? opened = _openFiles?.Invoke(null);
                return Task.FromResult(opened ?? Array.Empty<IStorageFile>());
            }

            if (targetMethod?.ReturnType == typeof(Task))
            {
                return Task.CompletedTask;
            }

            return null;
        }
    }
}
