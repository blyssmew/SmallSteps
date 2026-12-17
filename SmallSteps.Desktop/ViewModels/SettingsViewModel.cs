// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.IO;
using SmallSteps.Desktop;
using SmallSteps.Desktop.Services;
using SmallSteps.Infrastructure.Transfer;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly DesktopPreferences _preferences;
    private readonly SqliteDataTransferService _dataTransfer;
    private readonly TrackerStore _trackerStore;
    private AppPalette _selectedPalette;
    private AppThemeMode _selectedThemeMode;
    private string _statusMessage = string.Empty;
    private bool _isImportConfirmationVisible;

    public SettingsViewModel(
        string databasePath,
        DesktopPreferences preferences,
        SqliteDataTransferService dataTransfer,
        TrackerStore trackerStore)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("A database path is required.", nameof(databasePath));
        }

        ArgumentNullException.ThrowIfNull(preferences);
        _dataTransfer = dataTransfer ?? throw new ArgumentNullException(nameof(dataTransfer));
        _trackerStore = trackerStore ?? throw new ArgumentNullException(nameof(trackerStore));

        _databasePath = Path.GetFullPath(databasePath);
        _preferences = preferences;
        _selectedPalette = preferences.SelectedPalette;
        _selectedThemeMode = preferences.SelectedThemeMode;

        SelectBlueCommand = new RelayCommand(() => SelectPalette(AppPalette.Blue));
        SelectPinkCommand = new RelayCommand(() => SelectPalette(AppPalette.Pink));
        SelectPurpleCommand = new RelayCommand(() => SelectPalette(AppPalette.Purple));
        SelectBeigeCommand = new RelayCommand(() => SelectPalette(AppPalette.Beige));
        SelectSystemThemeModeCommand = new RelayCommand(() => SelectThemeMode(AppThemeMode.System));
        SelectLightThemeModeCommand = new RelayCommand(() => SelectThemeMode(AppThemeMode.Light));
        SelectDarkThemeModeCommand = new RelayCommand(() => SelectThemeMode(AppThemeMode.Dark));
        ApplyThemeCommand = new RelayCommand(ApplyTheme);
        RequestImportCommand = new RelayCommand(() => IsImportConfirmationVisible = true);
        CancelImportCommand = new RelayCommand(() => IsImportConfirmationVisible = false);
    }

    public RelayCommand SelectBlueCommand { get; }
    public RelayCommand SelectPinkCommand { get; }
    public RelayCommand SelectPurpleCommand { get; }
    public RelayCommand SelectBeigeCommand { get; }
    public RelayCommand SelectSystemThemeModeCommand { get; }
    public RelayCommand SelectLightThemeModeCommand { get; }
    public RelayCommand SelectDarkThemeModeCommand { get; }
    public RelayCommand ApplyThemeCommand { get; }
    public RelayCommand RequestImportCommand { get; }
    public RelayCommand CancelImportCommand { get; }

    public bool IsBlueSelected => SelectedPalette == AppPalette.Blue;
    public bool IsPinkSelected => SelectedPalette == AppPalette.Pink;
    public bool IsPurpleSelected => SelectedPalette == AppPalette.Purple;
    public bool IsBeigeSelected => SelectedPalette == AppPalette.Beige;
    public string SelectedPaletteLabel => SelectedPalette.ToString();
    public string SelectedPaletteDescription => $"Selected: {SelectedPaletteLabel}";
    public bool IsSystemThemeModeSelected => SelectedThemeMode == AppThemeMode.System;
    public bool IsLightThemeModeSelected => SelectedThemeMode == AppThemeMode.Light;
    public bool IsDarkThemeModeSelected => SelectedThemeMode == AppThemeMode.Dark;
    public string SelectedThemeModeDescription => SelectedThemeMode switch
    {
        AppThemeMode.System => "Follows your device's light or dark appearance automatically.",
        AppThemeMode.Light => "Always use the light appearance.",
        AppThemeMode.Dark => "Always use the dark appearance.",
        _ => "Follows your device's appearance."
    };
    public string DatabasePath => _databasePath;
    public string ExpectedDataFolder => Path.GetDirectoryName(_databasePath) ?? string.Empty;
    public string ThemeStorageDescription =>
        $"Your palette, appearance mode and pinned trackers are saved in {Path.GetFileName(_preferences.SettingsPath)}, beside the database.";

    public string StorageStatus =>
        "JSON is the complete restorable backup. CSV is a spreadsheet export only. Importing a JSON backup replaces all current trackers, fields, entries and responses.";

    public bool IsImportConfirmationVisible
    {
        get => _isImportConfirmationVisible;
        private set => SetProperty(ref _isImportConfirmationVisible, value);
    }

    public string ImportWarning =>
        "Restoring a JSON backup replaces every tracker, field, entry and response currently in this database. Export a backup first if you want to keep the current data.";

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    private AppPalette SelectedPalette
    {
        get => _selectedPalette;
        set
        {
            if (SetProperty(ref _selectedPalette, value))
            {
                OnPropertyChanged(nameof(IsBlueSelected));
                OnPropertyChanged(nameof(IsPinkSelected));
                OnPropertyChanged(nameof(IsPurpleSelected));
                OnPropertyChanged(nameof(IsBeigeSelected));
                OnPropertyChanged(nameof(SelectedPaletteLabel));
                OnPropertyChanged(nameof(SelectedPaletteDescription));
                StatusMessage = string.Empty;
            }
        }
    }

    private AppThemeMode SelectedThemeMode
    {
        get => _selectedThemeMode;
        set
        {
            if (SetProperty(ref _selectedThemeMode, value))
            {
                OnPropertyChanged(nameof(IsSystemThemeModeSelected));
                OnPropertyChanged(nameof(IsLightThemeModeSelected));
                OnPropertyChanged(nameof(IsDarkThemeModeSelected));
                OnPropertyChanged(nameof(SelectedThemeModeDescription));
                StatusMessage = string.Empty;
            }
        }
    }

    private void SelectPalette(AppPalette palette) => SelectedPalette = palette;

    private void SelectThemeMode(AppThemeMode themeMode) => SelectedThemeMode = themeMode;

    private void ApplyTheme()
    {
        PaletteManager.SetAppearance(SelectedPalette, SelectedThemeMode);

        try
        {
            _preferences.SaveSelectedAppearance(SelectedPalette, SelectedThemeMode);
            StatusMessage = $"{SelectedPaletteLabel} palette with {SelectedThemeMode.ToString().ToLowerInvariant()} appearance applied and saved.";
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException)
        {
            StatusMessage = $"Theme applied, but its preference could not be saved: {exception.Message}";
        }
    }

    public void ExportJson(Stream destination)
    {
        try
        {
            _dataTransfer.ExportJson(destination);
            StatusMessage = "JSON backup exported successfully.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"JSON export failed: {exception.Message}";
        }
    }

    public void ExportCsv(Stream destination)
    {
        try
        {
            _dataTransfer.ExportCsv(destination);
            StatusMessage = "CSV export created successfully.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"CSV export failed: {exception.Message}";
        }
    }

    public void ImportJson(Stream source)
    {
        if (!IsImportConfirmationVisible)
        {
            return;
        }

        try
        {
            _dataTransfer.ImportJson(source);
            IsImportConfirmationVisible = false;

            try
            {
                _trackerStore.Reload();
                StatusMessage = "JSON backup restored successfully.";
            }
            catch (Exception exception)
            {
                StatusMessage = $"Backup restored, but the desktop lists could not refresh: {exception.Message}";
            }
        }
        catch (Exception exception)
        {
            StatusMessage = $"Import failed: {exception.Message}";
        }
    }

    public void ReportFileDialogError(string operation, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        StatusMessage = $"{operation} could not be completed: {exception.Message}";
    }

}
