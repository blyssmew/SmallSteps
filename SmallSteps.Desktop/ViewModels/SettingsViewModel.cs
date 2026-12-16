// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Desktop.ViewModels;

using System;
using System.IO;
using SmallSteps.Desktop;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private AppPalette _selectedPalette = AppPalette.Pink;
    private string _statusMessage = string.Empty;

    public SettingsViewModel(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("A database path is required.", nameof(databasePath));
        }

        _databasePath = Path.GetFullPath(databasePath);

        SelectBlueCommand = new RelayCommand(() => SelectPalette(AppPalette.Blue));
        SelectPinkCommand = new RelayCommand(() => SelectPalette(AppPalette.Pink));
        SelectPurpleCommand = new RelayCommand(() => SelectPalette(AppPalette.Purple));
        SelectBeigeCommand = new RelayCommand(() => SelectPalette(AppPalette.Beige));
        ApplyThemeCommand = new RelayCommand(ApplyTheme);
    }

    public RelayCommand SelectBlueCommand { get; }
    public RelayCommand SelectPinkCommand { get; }
    public RelayCommand SelectPurpleCommand { get; }
    public RelayCommand SelectBeigeCommand { get; }
    public RelayCommand ApplyThemeCommand { get; }

    public bool IsBlueSelected => SelectedPalette == AppPalette.Blue;
    public bool IsPinkSelected => SelectedPalette == AppPalette.Pink;
    public bool IsPurpleSelected => SelectedPalette == AppPalette.Purple;
    public bool IsBeigeSelected => SelectedPalette == AppPalette.Beige;
    public string SelectedPaletteLabel => SelectedPalette.ToString();
    public string SelectedPaletteDescription => $"Selected: {SelectedPaletteLabel}";
    public string DatabasePath => _databasePath;
    public string ExpectedDataFolder => Path.GetDirectoryName(_databasePath) ?? string.Empty;

    public string StorageStatus =>
        "Trackers, fields, entries and responses are saved in this SQLite database. Export and folder relocation are planned for a later step.";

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

    private void SelectPalette(AppPalette palette) => SelectedPalette = palette;

    private void ApplyTheme()
    {
        PaletteManager.SetPalette(SelectedPalette);
        StatusMessage = $"{SelectedPaletteLabel} theme applied for this session.";
    }
}
