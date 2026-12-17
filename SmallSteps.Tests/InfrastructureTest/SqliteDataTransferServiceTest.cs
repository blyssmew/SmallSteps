// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SmallSteps.Application.Abstractions;
using SmallSteps.Application.Entries;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Trackers;
using SmallSteps.Infrastructure.Persistence;
using SmallSteps.Infrastructure.Transfer;

public sealed class SqliteDataTransferServiceTest : IDisposable
{
    private readonly string _directoryPath;
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly SqliteTrackerRepository _trackerRepository;
    private readonly SqliteEntryRepository _entryRepository;
    private readonly SqliteDataTransferService _service;

    public SqliteDataTransferServiceTest()
    {
        _directoryPath = Path.Combine(
            Path.GetTempPath(),
            "SmallSteps.Tests",
            Guid.NewGuid().ToString("N"));

        _connectionFactory = new SqliteConnectionFactory(
            Path.Combine(_directoryPath, "smallsteps.db"));

        new SmallStepsDatabase(_connectionFactory).Initialize();

        _trackerRepository = new SqliteTrackerRepository(_connectionFactory);
        _entryRepository = new SqliteEntryRepository(_connectionFactory);
        _service = new SqliteDataTransferService(
            _connectionFactory,
            _trackerRepository,
            _entryRepository);
    }

    [Fact]
    public void ExportJson_AndImportJson_ShouldRoundTripAllTrackerData()
    {
        // Arrange
        Tracker tracker = new(
            "Vocalisation",
            "🗣️",
            "Practice sessions and personal observations.");

        FieldDefinition checkbox = new("Practice completed?", FieldType.Checkbox, 0);
        FieldDefinition duration = new("Duration", FieldType.Duration, 1);
        FieldDefinition notes = new("Notes", FieldType.Text, 2);
        FieldDefinition optional = new("Optional note", FieldType.Text, 3);

        tracker.AddField(checkbox);
        tracker.AddField(duration);
        tracker.AddField(notes);
        tracker.AddField(optional);
        _trackerRepository.Add(tracker);

        DateTimeOffset date = new(2026, 12, 16, 18, 30, 0, TimeSpan.FromHours(-5));
        Entry originalEntry = new AddEntryUseCase(_trackerRepository, _entryRepository).Execute(
            tracker.Id,
            date,
            new Dictionary<Guid, object>
            {
                [checkbox.Id] = false,
                [duration.Id] = 0,
                [notes.Id] = string.Empty
            });

        Tracker archivedTracker = new("Archived tracker");
        archivedTracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        archivedTracker.Archive();
        _trackerRepository.Add(archivedTracker);

        using MemoryStream backup = new();

        // Act — export, add data that should be replaced, then restore.
        _service.ExportJson(backup);
        string json = Encoding.UTF8.GetString(backup.ToArray());
        Assert.Contains("\"formatVersion\": 1", json);

        Tracker extraTracker = new("Should be replaced");
        extraTracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(extraTracker);

        backup.Position = 0;
        _service.ImportJson(backup);

        // Assert
        IReadOnlyList<Tracker> restoredTrackers = _trackerRepository.GetAll();
        Assert.Equal(2, restoredTrackers.Count);

        Tracker restoredTracker = Assert.Single(
            restoredTrackers,
            item => item.Id == tracker.Id);
        Assert.Equal("Vocalisation", restoredTracker.Name);
        Assert.Equal("🗣️", restoredTracker.Icon);
        Assert.Equal(tracker.Description, restoredTracker.Description);
        Assert.False(restoredTracker.IsArchived);
        Assert.Equal(4, restoredTracker.Fields.Count);
        Assert.Equal(
            tracker.Fields.Select(field => field.Id),
            restoredTracker.Fields.Select(field => field.Id));
        Assert.Equal(
            tracker.Fields.Select(field => field.DisplayOrder),
            restoredTracker.Fields.Select(field => field.DisplayOrder));

        Tracker restoredArchivedTracker = Assert.Single(
            restoredTrackers,
            item => item.Id == archivedTracker.Id);
        Assert.True(restoredArchivedTracker.IsArchived);
        Assert.Empty(_entryRepository.GetByTrackerId(archivedTracker.Id));

        Entry restoredEntry = Assert.Single(_entryRepository.GetByTrackerId(tracker.Id));
        Assert.Equal(originalEntry.Id, restoredEntry.Id);
        Assert.Equal(date.ToUniversalTime(), restoredEntry.Date);
        Assert.Equal(
            originalEntry.Responses.Select(response => response.Id).OrderBy(id => id),
            restoredEntry.Responses.Select(response => response.Id).OrderBy(id => id));

        AssertResponse(restoredEntry, checkbox.Id, expected: false);
        AssertResponse(restoredEntry, duration.Id, expected: 0);
        AssertResponse(restoredEntry, notes.Id, expected: string.Empty);
        AssertResponse(restoredEntry, optional.Id, expected: null);
    }

    [Fact]
    public void ImportJson_WithUnsupportedFormatVersion_ShouldNotChangeExistingData()
    {
        // Arrange
        Tracker existingTracker = new("Keep this tracker");
        existingTracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(existingTracker);

        using MemoryStream invalidBackup = new(Encoding.UTF8.GetBytes(
            "{\"formatVersion\":99,\"trackers\":[]}"));

        // Act / Assert
        Assert.Throws<InvalidDataException>(() => _service.ImportJson(invalidBackup));
        Assert.Equal(existingTracker.Id, Assert.Single(_trackerRepository.GetAll()).Id);
    }

    [Fact]
    public void ExportCsv_ShouldIncludeTrackerAndEntryDataAndProtectFormulaLikeText()
    {
        // Arrange
        Tracker tracker = new("=Tracker name", "🗣️", "CSV test");
        FieldDefinition notes = new("Notes", FieldType.Text, 0);
        tracker.AddField(notes);
        _trackerRepository.Add(tracker);

        Tracker trackerWithoutEntries = new("Empty tracker");
        trackerWithoutEntries.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(trackerWithoutEntries);

        new AddEntryUseCase(_trackerRepository, _entryRepository).Execute(
            tracker.Id,
            new DateTimeOffset(2026, 12, 16, 18, 0, 0, TimeSpan.Zero),
            new Dictionary<Guid, object>
            {
                [notes.Id] = "=HYPERLINK(\"https://example.com\")"
            });

        using MemoryStream csv = new();

        // Act
        _service.ExportCsv(csv);
        string contents = Encoding.UTF8.GetString(csv.ToArray());

        // Assert
        Assert.Contains("RecordType", contents);
        Assert.Contains("TrackerFields", contents);
        Assert.Contains("\"Tracker\"", contents);
        Assert.Contains($"Field:{notes.Id:D}:Notes (Text)", contents);
        Assert.Contains("'=Tracker name", contents);
        Assert.Contains("'=HYPERLINK", contents);
    }

    private static void AssertResponse(Entry entry, Guid fieldId, object? expected)
    {
        var response = Assert.Single(entry.Responses, item => item.FieldDefinitionId == fieldId);
        bool hasValue = response.TryGetValue(out object? actual);

        if (expected is null)
        {
            Assert.False(hasValue);
            Assert.Null(actual);
            return;
        }

        Assert.True(hasValue);
        Assert.Equal(expected, actual);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}
