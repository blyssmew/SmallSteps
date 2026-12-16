// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using SmallSteps.Domain.Fields;

namespace SmallSteps.Desktop.ViewModels;

/// <summary>
/// A lightweight field definition used only by the desktop UI preview.
/// It is deliberately not a Domain FieldDefinition and is not persisted.
/// </summary>
public sealed class PreviewFieldDefinition(Guid id, string name, FieldType type)
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public FieldType Type { get; } = type;
}

/// <summary>
/// Temporary in-memory tracker state used while the desktop interface is being reviewed.
/// </summary>
public sealed class TrackerPreviewViewModel : ViewModelBase
{
    private readonly Action<TrackerPreviewViewModel, bool> _openTracker;
    private string _name;
    private string _icon;
    private string _description;
    private bool _isArchived;

    public TrackerPreviewViewModel(
        string name,
        string icon,
        string description,
        IEnumerable<PreviewFieldDefinition> fields,
        Action<TrackerPreviewViewModel, bool> openTracker)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(openTracker);

        Id = Guid.NewGuid();
        _name = name;
        _icon = icon;
        _description = description;
        _openTracker = openTracker;

        Fields = new ObservableCollection<PreviewFieldDefinition>(fields);
        Entries = new ObservableCollection<EntryPreviewViewModel>();
        Entries.CollectionChanged += OnEntriesChanged;

        OpenCommand = new RelayCommand(() => _openTracker(this, false));
        LogEntryCommand = new RelayCommand(() => _openTracker(this, true), () => !IsArchived);
        RestoreCommand = new RelayCommand(() => IsArchived = false, () => IsArchived);
    }

    public Guid Id { get; }
    public ObservableCollection<PreviewFieldDefinition> Fields { get; }
    public ObservableCollection<EntryPreviewViewModel> Entries { get; }
    public ICommand OpenCommand { get; }
    public ICommand LogEntryCommand { get; }
    public ICommand RestoreCommand { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
            {
                OnPropertyChanged(nameof(CardTitle));
                foreach (EntryPreviewViewModel entry in Entries)
                {
                    entry.TrackerName = value;
                }
            }
        }
    }

    public string Icon
    {
        get => _icon;
        set => SetProperty(ref _icon, value);
    }

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public bool IsArchived
    {
        get => _isArchived;
        set
        {
            if (SetProperty(ref _isArchived, value))
            {
                OnPropertyChanged(nameof(CanLogEntry));
                ((RelayCommand)LogEntryCommand).NotifyCanExecuteChanged();
                ((RelayCommand)RestoreCommand).NotifyCanExecuteChanged();
            }
        }
    }

    public string CardTitle => string.IsNullOrWhiteSpace(Icon) ? Name : $"{Icon}  {Name}";
    public bool CanLogEntry => !IsArchived;
    public string EntryCountLabel => $"Entries: {Entries.Count}";
    public bool HasEntries => Entries.Count > 0;
    public bool HasNoEntries => Entries.Count == 0;
    public string LastUpdatedLabel => Entries.Count == 0
        ? "No entries yet"
        : $"Last entry: {Entries[0].Date.ToLocalTime():MMM d, h:mm tt}";

    public EntryPreviewViewModel AddEntry(DateTimeOffset date, IReadOnlyDictionary<Guid, object> values)
    {
        EntryPreviewViewModel entry = new(Name, date, Fields, values);
        int index = 0;
        while (index < Entries.Count && Entries[index].Date >= date)
        {
            index++;
        }

        Entries.Insert(index, entry);
        return entry;
    }

    public void RemoveEntry(EntryPreviewViewModel entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entries.Remove(entry);
    }

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(EntryCountLabel));
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(HasNoEntries));
        OnPropertyChanged(nameof(LastUpdatedLabel));
    }
}

public sealed class EntryPreviewViewModel : ViewModelBase
{
    private readonly IReadOnlyList<PreviewFieldDefinition> _fields;
    private Dictionary<Guid, object> _values;
    private DateTimeOffset _date;
    private string _trackerName;

    public EntryPreviewViewModel(
        string trackerName,
        DateTimeOffset date,
        IEnumerable<PreviewFieldDefinition> fields,
        IReadOnlyDictionary<Guid, object> values)
    {
        _fields = fields.ToArray();
        _values = values.ToDictionary(pair => pair.Key, pair => pair.Value);
        _date = date;
        _trackerName = trackerName;

        EditCommand = new RelayCommand(() => _editAction?.Invoke(this), () => _canEdit?.Invoke() ?? true);
        DeleteCommand = new RelayCommand(() => _deleteAction?.Invoke(this), () => _canEdit?.Invoke() ?? true);
    }

    private Action<EntryPreviewViewModel>? _editAction;
    private Action<EntryPreviewViewModel>? _deleteAction;
    private Func<bool>? _canEdit;

    public Guid Id { get; } = Guid.NewGuid();
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public DateTimeOffset Date => _date;
    public IReadOnlyDictionary<Guid, object> Values => _values;

    public string TrackerName
    {
        get => _trackerName;
        set => SetProperty(ref _trackerName, value);
    }

    public string DateLabel => _date.ToLocalTime().ToString("MMMM d, yyyy 'at' h:mm tt", CultureInfo.CurrentCulture);

    public string Summary
    {
        get
        {
            List<string> parts = new();

            foreach (PreviewFieldDefinition previewField in _fields)
            {
                if (!_values.TryGetValue(previewField.Id, out object? value)
                    || value is null)
                {
                    continue;
                }

                string displayValue = previewField.Type switch
                {
                    FieldType.Checkbox => (bool)value ? "Yes" : "No",
                    FieldType.Duration => $"{value} min",
                    FieldType.Text => value.ToString() ?? string.Empty,
                    _ => value.ToString() ?? string.Empty
                };

                if (previewField.Type == FieldType.Text
                    && string.IsNullOrWhiteSpace(displayValue))
                {
                    continue;
                }

                parts.Add($"{previewField.Name}: {displayValue}");
            }

            return parts.Count == 0
                ? "No fields were answered."
                : string.Join("  •  ", parts);
        }
    }

    public void SetActions(
        Action<EntryPreviewViewModel> editAction,
        Action<EntryPreviewViewModel> deleteAction,
        Func<bool> canEdit)
    {
        _editAction = editAction;
        _deleteAction = deleteAction;
        _canEdit = canEdit;
        ((RelayCommand)EditCommand).NotifyCanExecuteChanged();
        ((RelayCommand)DeleteCommand).NotifyCanExecuteChanged();
    }

    public void Update(DateTimeOffset date, IReadOnlyDictionary<Guid, object> values)
    {
        _date = date;
        _values = values.ToDictionary(pair => pair.Key, pair => pair.Value);
        OnPropertyChanged(nameof(Date));
        OnPropertyChanged(nameof(DateLabel));
        OnPropertyChanged(nameof(Summary));
    }
}

public sealed class EntryFieldInputViewModel : ViewModelBase
{
    private string _textValue = string.Empty;
    private bool _booleanValue;

    public EntryFieldInputViewModel(PreviewFieldDefinition field)
    {
        FieldId = field.Id;
        Name = field.Name;
        Type = field.Type;
    }

    public Guid FieldId { get; }
    public string Name { get; }
    public FieldType Type { get; }
    public bool IsCheckbox => Type == FieldType.Checkbox;
    public bool IsDuration => Type == FieldType.Duration;
    public bool IsText => Type == FieldType.Text;
    public string InputLabel => IsDuration ? $"{Name} (minutes)" : Name;

    public string TextValue
    {
        get => _textValue;
        set => SetProperty(ref _textValue, value);
    }

    public bool BooleanValue
    {
        get => _booleanValue;
        set => SetProperty(ref _booleanValue, value);
    }

    public void SetValue(object value)
    {
        switch (Type)
        {
            case FieldType.Checkbox:
                BooleanValue = (bool)value;
                break;
            case FieldType.Duration:
                TextValue = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                break;
            case FieldType.Text:
                TextValue = value.ToString() ?? string.Empty;
                break;
        }
    }
}

public sealed class TrackerFieldDraftViewModel : ViewModelBase
{
    private string _name;
    private string _selectedType;
    private Action<TrackerFieldDraftViewModel>? _removeAction;

    public TrackerFieldDraftViewModel(string name = "New field", string selectedType = "Text")
    {
        _name = name;
        _selectedType = selectedType;
        RemoveCommand = new RelayCommand(() => _removeAction?.Invoke(this));
    }

    public IReadOnlyList<string> TypeOptions { get; } = new[] { "Checkbox", "Duration", "Text" };
    public ICommand RemoveCommand { get; }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string SelectedType
    {
        get => _selectedType;
        set => SetProperty(ref _selectedType, value);
    }

    public void SetRemoveAction(Action<TrackerFieldDraftViewModel> removeAction)
    {
        _removeAction = removeAction;
    }
}

/// <summary>
/// A deliberately temporary store for polishing navigation and interaction before persistence wiring.
/// </summary>
public sealed class TrackerPreviewStore
{
    private readonly Action<TrackerPreviewViewModel, bool> _openTracker;

    public TrackerPreviewStore(Action<TrackerPreviewViewModel, bool> openTracker)
    {
        _openTracker = openTracker ?? throw new ArgumentNullException(nameof(openTracker));
        Trackers = new ObservableCollection<TrackerPreviewViewModel>();
        SeedPreviewData();
    }

    public ObservableCollection<TrackerPreviewViewModel> Trackers { get; }

    public TrackerPreviewViewModel? PinnedTracker =>
        Trackers.FirstOrDefault(tracker => !tracker.IsArchived) ?? Trackers.FirstOrDefault();

    public TrackerPreviewViewModel CreateTracker(
        string name,
        string icon,
        string description,
        IEnumerable<PreviewFieldDefinition> fields)
    {
        TrackerPreviewViewModel tracker = new(name, icon, description, fields, _openTracker);
        Trackers.Add(tracker);
        return tracker;
    }

    private void SeedPreviewData()
    {
        TrackerPreviewViewModel vocalisation = CreateTracker(
            "Vocalisation",
            "🗣️",
            "Daily pitch and speech exercises.",
            [
                new PreviewFieldDefinition(Guid.NewGuid(), "Completed practice", FieldType.Checkbox),
                new PreviewFieldDefinition(Guid.NewGuid(), "Duration", FieldType.Duration),
                new PreviewFieldDefinition(Guid.NewGuid(), "Notes", FieldType.Text)
            ]);

        vocalisation.AddEntry(
            DateTimeOffset.Now.AddDays(-1).Date.AddHours(20),
            new Dictionary<Guid, object>
            {
                [vocalisation.Fields[0].Id] = true,
                [vocalisation.Fields[1].Id] = 20,
                [vocalisation.Fields[2].Id] = "Focused on breath support and resonance."
            });

        vocalisation.AddEntry(
            DateTimeOffset.Now.AddDays(-2).Date.AddHours(19),
            new Dictionary<Guid, object>
            {
                [vocalisation.Fields[0].Id] = true,
                [vocalisation.Fields[1].Id] = 15,
                [vocalisation.Fields[2].Id] = "Kept the warm-up gentle."
            });

        TrackerPreviewViewModel walk = CreateTracker(
            "Daily Walk",
            "🚶",
            "A little fresh air and movement.",
            [
                new PreviewFieldDefinition(Guid.NewGuid(), "Went outside", FieldType.Checkbox),
                new PreviewFieldDefinition(Guid.NewGuid(), "Duration", FieldType.Duration),
                new PreviewFieldDefinition(Guid.NewGuid(), "Notes", FieldType.Text)
            ]);

        walk.AddEntry(
            DateTimeOffset.Now.AddHours(-4),
            new Dictionary<Guid, object>
            {
                [walk.Fields[0].Id] = true,
                [walk.Fields[1].Id] = 35,
                [walk.Fields[2].Id] = "A calm walk through the park."
            });

        TrackerPreviewViewModel journal = CreateTracker(
            "Identity Journaling",
            "📖",
            "Space for thoughts, ideas, and reflections.",
            [
                new PreviewFieldDefinition(Guid.NewGuid(), "Wrote today", FieldType.Checkbox),
                new PreviewFieldDefinition(Guid.NewGuid(), "Notes", FieldType.Text)
            ]);

        journal.AddEntry(
            DateTimeOffset.Now.AddDays(-1).Date.AddHours(21),
            new Dictionary<Guid, object>
            {
                [journal.Fields[0].Id] = true,
                [journal.Fields[1].Id] = "Made time to write a few thoughts."
            });

        TrackerPreviewViewModel archived = CreateTracker(
            "Old Stretch Routine",
            "🧘",
            "A routine kept here as an example of an archived tracker.",
            [
                new PreviewFieldDefinition(Guid.NewGuid(), "Session completed", FieldType.Checkbox),
                new PreviewFieldDefinition(Guid.NewGuid(), "Duration", FieldType.Duration)
            ]);
        archived.IsArchived = true;
    }
}
