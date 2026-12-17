
// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest;

using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Reflection;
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
    public void PrivateFieldAndResponseValidation_ShouldCoverUnknownValues()
    {
        MethodInfo tryParseFieldType = typeof(SqliteDataTransferService).GetMethod(
            "TryParseFieldType",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        object?[] checkboxArguments = ["Checkbox", null];
        Assert.True((bool)tryParseFieldType.Invoke(null, checkboxArguments)!);
        Assert.Equal(FieldType.Checkbox, checkboxArguments[1]);
        Assert.False((bool)tryParseFieldType.Invoke(null, ["Unknown", null])!);

        MethodInfo hasValidResponseValue = typeof(SqliteDataTransferService).GetMethod(
            "HasValidResponseValue",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        Type responseBackupType = typeof(SqliteDataTransferService).GetNestedType(
            "ResponseBackup",
            BindingFlags.NonPublic)!;
        object responseBackup = Activator.CreateInstance(responseBackupType)!;
        responseBackupType.GetProperty("Type")!.SetValue(responseBackup, "Unknown");
        responseBackupType.GetProperty("HasValue")!.SetValue(responseBackup, true);
        Assert.False((bool)hasValidResponseValue.Invoke(null, [responseBackup])!);

    }

    [Fact]
    public void Constructor_ShouldRejectNullDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new SqliteDataTransferService(
            null!, _trackerRepository, _entryRepository));
        Assert.Throws<ArgumentNullException>(() => new SqliteDataTransferService(
            _connectionFactory, null!, _entryRepository));
        Assert.Throws<ArgumentNullException>(() => new SqliteDataTransferService(
            _connectionFactory, _trackerRepository, null!));
    }

    [Fact]
    public void ExportMethods_ShouldRejectNullAndNonWritableDestinationStreams()
    {
        Assert.Throws<ArgumentNullException>(() => _service.ExportJson(null!));
        Assert.Throws<ArgumentNullException>(() => _service.ExportCsv(null!));

        using MemoryStream readOnlyJson = new(Array.Empty<byte>(), writable: false);
        using MemoryStream readOnlyCsv = new(Array.Empty<byte>(), writable: false);

        Assert.Throws<ArgumentException>(() => _service.ExportJson(readOnlyJson));
        Assert.Throws<ArgumentException>(() => _service.ExportCsv(readOnlyCsv));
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
    public void ImportJson_ShouldAcceptTheUserProvidedFormatVersionOneBackup()
    {
        // This fixture intentionally mirrors the JSON structure produced by the
        // user's existing SmallSteps export, including escaped Unicode and UTC offset.
        const string backupJson = """
        {
          "formatVersion": 1,
          "exportedAtUtc": "2026-12-17T00:23:45.4835421\u002B00:00",
          "trackers": [
            {
              "id": "56e73931-cfd6-49b6-a010-de6f135bb0d1",
              "name": "Vocalisation",
              "icon": "\u2728",
              "description": "Vocal training",
              "isArchived": false,
              "fields": [
                { "id": "e322a989-c8a3-4b33-993a-1f2b0dd20671", "name": "Did i practiced ?", "type": "Checkbox", "displayOrder": 0 },
                { "id": "deb4cb53-dc71-4d9e-b86c-f29c0ce2f6b2", "name": "How long ?", "type": "Duration", "displayOrder": 1 },
                { "id": "0e96ba07-5449-40ec-be61-d41253dd4e7d", "name": "What method ?", "type": "Text", "displayOrder": 2 },
                { "id": "2cd08926-09cd-49d5-b68d-787aad06e981", "name": "Other notes.", "type": "Text", "displayOrder": 3 }
              ],
              "entries": [
                {
                  "id": "ddbe55a4-a4b5-4a5f-a759-f509296012b4",
                  "dateUtc": "2026-12-16T23:31:03.4653879+00:00",
                  "responses": [
                    {
                      "id": "57a5c670-c0cc-4479-9cf2-41ac6b112063",
                      "fieldDefinitionId": "0e96ba07-5449-40ec-be61-d41253dd4e7d",
                      "type": "Text",
                      "hasValue": true,
                      "booleanValue": null,
                      "integerValue": null,
                      "textValue": "Roaring"
                    },
                    {
                      "id": "e8a0f8af-e421-4675-bc58-de8156e44930",
                      "fieldDefinitionId": "2cd08926-09cd-49d5-b68d-787aad06e981",
                      "type": "Text",
                      "hasValue": true,
                      "booleanValue": null,
                      "integerValue": null,
                      "textValue": "Felt nice"
                    },
                    {
                      "id": "1e6fe863-5cbb-4002-bed6-1ee9b20dd647",
                      "fieldDefinitionId": "deb4cb53-dc71-4d9e-b86c-f29c0ce2f6b2",
                      "type": "Duration",
                      "hasValue": true,
                      "booleanValue": null,
                      "integerValue": 15,
                      "textValue": null
                    },
                    {
                      "id": "1eeb69ea-8f9b-4878-832e-9742d70ad54e",
                      "fieldDefinitionId": "e322a989-c8a3-4b33-993a-1f2b0dd20671",
                      "type": "Checkbox",
                      "hasValue": true,
                      "booleanValue": true,
                      "integerValue": null,
                      "textValue": null
                    }
                  ]
                }
              ]
            }
          ]
        }
        """;

        using MemoryStream source = new(Encoding.UTF8.GetBytes(backupJson));

        // Act
        _service.ImportJson(source);

        // Assert
        Tracker tracker = Assert.Single(_trackerRepository.GetAll());
        Assert.Equal(Guid.Parse("56e73931-cfd6-49b6-a010-de6f135bb0d1"), tracker.Id);
        Assert.Equal("Vocalisation", tracker.Name);
        Assert.Equal("✨", tracker.Icon);
        Assert.Equal("Vocal training", tracker.Description);
        Assert.False(tracker.IsArchived);

        Assert.Collection(
            tracker.Fields.OrderBy(field => field.DisplayOrder),
            field => Assert.Equal("Did i practiced ?", field.Name),
            field => Assert.Equal("How long ?", field.Name),
            field => Assert.Equal("What method ?", field.Name),
            field => Assert.Equal("Other notes.", field.Name));

        Entry entry = Assert.Single(_entryRepository.GetByTrackerId(tracker.Id));
        Assert.Equal(Guid.Parse("ddbe55a4-a4b5-4a5f-a759-f509296012b4"), entry.Id);
        Assert.Equal(
            DateTimeOffset.Parse("2026-12-16T23:31:03.4653879+00:00", CultureInfo.InvariantCulture),
            entry.Date);

        AssertResponse(entry, Guid.Parse("e322a989-c8a3-4b33-993a-1f2b0dd20671"), expected: true);
        AssertResponse(entry, Guid.Parse("deb4cb53-dc71-4d9e-b86c-f29c0ce2f6b2"), expected: 15);
        AssertResponse(entry, Guid.Parse("0e96ba07-5449-40ec-be61-d41253dd4e7d"), expected: "Roaring");
        AssertResponse(entry, Guid.Parse("2cd08926-09cd-49d5-b68d-787aad06e981"), expected: "Felt nice");
    }

    [Fact]
    public void ExportJson_AndImportJson_ShouldPreserveMixedActiveArchivedAndEmptyTrackers()
    {
        // Arrange: one active tracker with several entries and all value states.
        Tracker activeTracker = new(
            "Vocalisation",
            "✨",
            "Sessions with Unicode: voix, progrès, ✓");

        FieldDefinition practiced = new("Did I practice?", FieldType.Checkbox, 0);
        FieldDefinition duration = new("Duration", FieldType.Duration, 1);
        FieldDefinition method = new("Method", FieldType.Text, 2);
        FieldDefinition notes = new("Notes", FieldType.Text, 3);
        FieldDefinition optional = new("Optional note", FieldType.Text, 4);

        activeTracker.AddField(practiced);
        activeTracker.AddField(duration);
        activeTracker.AddField(method);
        activeTracker.AddField(notes);
        activeTracker.AddField(optional);
        _trackerRepository.Add(activeTracker);

        AddEntryUseCase addEntry = new(_trackerRepository, _entryRepository);
        DateTimeOffset earlierSameDay = new(2026, 12, 16, 18, 30, 0, TimeSpan.FromHours(-5));
        DateTimeOffset laterSameDay = new(2026, 12, 16, 21, 15, 0, TimeSpan.FromHours(-5));

        Entry earlierEntry = addEntry.Execute(
            activeTracker.Id,
            earlierSameDay,
            new Dictionary<Guid, object>
            {
                [practiced.Id] = true,
                [duration.Id] = 15,
                [method.Id] = "Roaring",
                [notes.Id] = "Felt nice ✓",
                [optional.Id] = string.Empty
            });

        Entry laterEntry = addEntry.Execute(
            activeTracker.Id,
            laterSameDay,
            new Dictionary<Guid, object>
            {
                [practiced.Id] = false,
                [duration.Id] = 0,
                [method.Id] = string.Empty
                // Notes and Optional note are deliberately unanswered.
            });

        // An archived tracker retains history that was created before archiving.
        Tracker archivedTracker = new("Archived tracker", "📦", "Historical data remains available.");
        FieldDefinition archivedNotes = new("Previous notes", FieldType.Text, 0);
        archivedTracker.AddField(archivedNotes);
        _trackerRepository.Add(archivedTracker);

        Entry archivedEntry = addEntry.Execute(
            archivedTracker.Id,
            new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero),
            new Dictionary<Guid, object> { [archivedNotes.Id] = "Saved before archiving" });
        archivedTracker.Archive();
        _trackerRepository.Update(archivedTracker);

        // Trackers without history are also valid export records.
        Tracker emptyActiveTracker = new("Empty active tracker");
        emptyActiveTracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(emptyActiveTracker);

        Tracker emptyArchivedTracker = new("Empty archived tracker", "🗂️", "No entries yet.");
        emptyArchivedTracker.Archive();
        _trackerRepository.Add(emptyArchivedTracker);

        using MemoryStream backup = new();

        // Act: export, add a record that must disappear, then restore.
        _service.ExportJson(backup);

        Tracker extraTracker = new("Must be replaced by restore");
        extraTracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(extraTracker);

        backup.Position = 0;
        _service.ImportJson(backup);

        // Assert: active/archived state, empty trackers, field order, IDs and history survive.
        IReadOnlyList<Tracker> restoredTrackers = _trackerRepository.GetAll();
        Assert.Equal(4, restoredTrackers.Count);
        Assert.DoesNotContain(restoredTrackers, tracker => tracker.Name == "Must be replaced by restore");

        Tracker restoredActive = Assert.Single(restoredTrackers, tracker => tracker.Id == activeTracker.Id);
        Assert.False(restoredActive.IsArchived);
        Assert.Equal(activeTracker.Name, restoredActive.Name);
        Assert.Equal(activeTracker.Icon, restoredActive.Icon);
        Assert.Equal(activeTracker.Description, restoredActive.Description);
        Assert.Equal(
            activeTracker.Fields.Select(field => field.Id),
            restoredActive.Fields.Select(field => field.Id));
        Assert.Equal(
            activeTracker.Fields.Select(field => field.DisplayOrder),
            restoredActive.Fields.Select(field => field.DisplayOrder));

        IReadOnlyList<Entry> restoredActiveEntries = _entryRepository.GetByTrackerId(activeTracker.Id);
        Assert.Equal(2, restoredActiveEntries.Count);
        Assert.Equal(laterEntry.Id, restoredActiveEntries[0].Id);
        Assert.Equal(earlierEntry.Id, restoredActiveEntries[1].Id);
        Assert.Equal(earlierSameDay.ToUniversalTime(), restoredActiveEntries[1].Date);
        Assert.Equal(laterSameDay.ToUniversalTime(), restoredActiveEntries[0].Date);

        Entry restoredEarlier = restoredActiveEntries[1];
        AssertResponse(restoredEarlier, practiced.Id, expected: true);
        AssertResponse(restoredEarlier, duration.Id, expected: 15);
        AssertResponse(restoredEarlier, method.Id, expected: "Roaring");
        AssertResponse(restoredEarlier, notes.Id, expected: "Felt nice ✓");
        AssertResponse(restoredEarlier, optional.Id, expected: string.Empty);

        Entry restoredLater = restoredActiveEntries[0];
        AssertResponse(restoredLater, practiced.Id, expected: false);
        AssertResponse(restoredLater, duration.Id, expected: 0);
        AssertResponse(restoredLater, method.Id, expected: string.Empty);
        AssertResponse(restoredLater, notes.Id, expected: null);
        AssertResponse(restoredLater, optional.Id, expected: null);

        Tracker restoredArchived = Assert.Single(restoredTrackers, tracker => tracker.Id == archivedTracker.Id);
        Assert.True(restoredArchived.IsArchived);
        Entry restoredArchivedEntry = Assert.Single(_entryRepository.GetByTrackerId(archivedTracker.Id));
        Assert.Equal(archivedEntry.Id, restoredArchivedEntry.Id);
        AssertResponse(restoredArchivedEntry, archivedNotes.Id, expected: "Saved before archiving");

        Tracker restoredEmptyActive = Assert.Single(restoredTrackers, tracker => tracker.Id == emptyActiveTracker.Id);
        Assert.False(restoredEmptyActive.IsArchived);
        Assert.Empty(_entryRepository.GetByTrackerId(emptyActiveTracker.Id));

        Tracker restoredEmptyArchived = Assert.Single(restoredTrackers, tracker => tracker.Id == emptyArchivedTracker.Id);
        Assert.True(restoredEmptyArchived.IsArchived);
        Assert.Empty(restoredEmptyArchived.Fields);
        Assert.Empty(_entryRepository.GetByTrackerId(emptyArchivedTracker.Id));
    }

    [Fact]
    public void ImportJson_WithResponseReferencingUnknownField_ShouldNotChangeExistingData()
    {
        // Arrange
        Tracker existingTracker = new("Keep this tracker");
        existingTracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(existingTracker);

        Guid trackerId = Guid.NewGuid();
        Guid fieldId = Guid.NewGuid();
        Guid missingFieldId = Guid.NewGuid();
        string invalidJson = $$"""
        {
          "formatVersion": 1,
          "exportedAtUtc": "2026-12-17T00:00:00+00:00",
          "trackers": [
            {
              "id": "{{trackerId:D}}",
              "name": "Invalid tracker",
              "icon": "✨",
              "description": "Invalid field reference",
              "isArchived": false,
              "fields": [
                { "id": "{{fieldId:D}}", "name": "Notes", "type": "Text", "displayOrder": 0 }
              ],
              "entries": [
                {
                  "id": "{{Guid.NewGuid():D}}",
                  "dateUtc": "2026-12-16T00:00:00+00:00",
                  "responses": [
                    {
                      "id": "{{Guid.NewGuid():D}}",
                      "fieldDefinitionId": "{{missingFieldId:D}}",
                      "type": "Text",
                      "hasValue": true,
                      "booleanValue": null,
                      "integerValue": null,
                      "textValue": "This must not import"
                    }
                  ]
                }
              ]
            }
          ]
        }
        """;

        using MemoryStream invalidBackup = new(Encoding.UTF8.GetBytes(invalidJson));

        // Act / Assert: validation happens before the replacement transaction begins.
        Assert.Throws<InvalidDataException>(() => _service.ImportJson(invalidBackup));
        Tracker preservedTracker = Assert.Single(_trackerRepository.GetAll());
        Assert.Equal(existingTracker.Id, preservedTracker.Id);
        Assert.Equal("Keep this tracker", preservedTracker.Name);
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
        FieldDefinition plus = new("Plus", FieldType.Text, 1);
        FieldDefinition minus = new("Minus", FieldType.Text, 2);
        FieldDefinition at = new("At", FieldType.Text, 3);
        FieldDefinition empty = new("Empty", FieldType.Text, 4);
        tracker.AddField(notes);
        tracker.AddField(plus);
        tracker.AddField(minus);
        tracker.AddField(at);
        tracker.AddField(empty);
        _trackerRepository.Add(tracker);

        Tracker trackerWithoutEntries = new("Empty tracker");
        trackerWithoutEntries.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        _trackerRepository.Add(trackerWithoutEntries);

        Tracker archivedTracker = new("Archived tracker", "📦", "CSV archived row");
        FieldDefinition archivedNotes = new("Previous notes", FieldType.Text, 0);
        archivedTracker.AddField(archivedNotes);
        _trackerRepository.Add(archivedTracker);
        new AddEntryUseCase(_trackerRepository, _entryRepository).Execute(
            archivedTracker.Id,
            new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
            new Dictionary<Guid, object> { [archivedNotes.Id] = "Archived history" });
        archivedTracker.Archive();
        _trackerRepository.Update(archivedTracker);

        new AddEntryUseCase(_trackerRepository, _entryRepository).Execute(
            tracker.Id,
            new DateTimeOffset(2026, 12, 16, 18, 0, 0, TimeSpan.Zero),
            new Dictionary<Guid, object>
            {
                [notes.Id] = "   =HYPERLINK(\"https://example.com\")",
                [plus.Id] = "+formula",
                [minus.Id] = "-formula",
                [at.Id] = "@formula",
                [empty.Id] = string.Empty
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
        Assert.Contains("'   =HYPERLINK", contents);
        Assert.Contains("\"'+formula\"", contents);
        Assert.Contains("\"'-formula\"", contents);
        Assert.Contains("\"'@formula\"", contents);
        Assert.Contains("Archived tracker", contents);
        Assert.Contains("CSV archived row", contents);
        Assert.Contains("Archived history", contents);
        Assert.Contains("\"true\"", contents);
    }

    [Fact]
    public void ImportJson_ShouldRejectMalformedTrackerFieldEntryAndResponseValuesWithoutReplacingExistingData()
    {
        Tracker preserved = new("Preserved tracker");
        FieldDefinition checkbox = new("Completed", FieldType.Checkbox, 0);
        FieldDefinition duration = new("Duration", FieldType.Duration, 1);
        FieldDefinition notes = new("Notes", FieldType.Text, 2);
        preserved.AddField(checkbox);
        preserved.AddField(duration);
        preserved.AddField(notes);
        _trackerRepository.Add(preserved);

        new AddEntryUseCase(_trackerRepository, _entryRepository).Execute(
            preserved.Id,
            new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero),
            new Dictionary<Guid, object>
            {
                [checkbox.Id] = true,
                [duration.Id] = 25,
                [notes.Id] = "valid backup"
            });

        using MemoryStream validBackup = new();
        _service.ExportJson(validBackup);
        string json = Encoding.UTF8.GetString(validBackup.ToArray());

        static JsonObject Tracker(JsonObject root) => root["trackers"]!.AsArray()[0]!.AsObject();
        static JsonArray Fields(JsonObject root) => Tracker(root)["fields"]!.AsArray();
        static JsonArray Entries(JsonObject root) => Tracker(root)["entries"]!.AsArray();
        static JsonArray Responses(JsonObject root) => Entries(root)[0]!.AsObject()["responses"]!.AsArray();
        static JsonObject Response(JsonObject root, int index) => Responses(root)[index]!.AsObject();
        static JsonObject ResponseOfType(JsonObject root, string type) => Responses(root)
            .Select(node => node!.AsObject())
            .Single(response => response["type"]!.GetValue<string>() == type);

        (string Name, Action<JsonObject> Mutate)[] invalidBackups =
        [
            ("null tracker collection", root => root["trackers"] = null),
            ("null tracker", root => root["trackers"]!.AsArray()[0] = null),
            ("empty tracker id", root => Tracker(root)["id"] = Guid.Empty.ToString("D")),
            ("duplicate tracker id", root => root["trackers"]!.AsArray().Add(Tracker(root).DeepClone())),
            ("blank tracker name", root => Tracker(root)["name"] = "  "),
            ("null tracker icon", root => Tracker(root)["icon"] = null),
            ("null tracker description", root => Tracker(root)["description"] = null),
            ("null field collection", root => Tracker(root)["fields"] = null),
            ("null entry collection", root => Tracker(root)["entries"] = null),
            ("null field", root => Fields(root)[0] = null),
            ("empty field id", root => Fields(root)[0]!["id"] = Guid.Empty.ToString("D")),
            ("duplicate field id", root => Fields(root)[1]!["id"] = Fields(root)[0]!["id"]!.GetValue<string>()),
            ("blank field name", root => Fields(root)[0]!["name"] = " "),
            ("negative field order", root => Fields(root)[0]!["displayOrder"] = -1),
            ("unknown field type", root => Fields(root)[0]!["type"] = "Unknown"),
            ("noncanonical field type", root => Fields(root)[0]!["type"] = "checkbox"),
            ("null entry", root => Entries(root)[0] = null),
            ("empty entry id", root => Entries(root)[0]!["id"] = Guid.Empty.ToString("D")),
            ("duplicate entry id", root => Entries(root).Add(Entries(root)[0]!.DeepClone())),
            ("blank entry date", root => Entries(root)[0]!["dateUtc"] = " "),
            ("invalid entry date", root => Entries(root)[0]!["dateUtc"] = "not-a-date"),
            ("null response collection", root => Entries(root)[0]!["responses"] = null),
            ("null response", root => Responses(root)[0] = null),
            ("empty response id", root => Response(root, 0)["id"] = Guid.Empty.ToString("D")),
            ("duplicate response id", root => Responses(root).Add(Response(root, 0).DeepClone())),
            ("duplicate response field", root =>
            {
                JsonObject duplicate = (JsonObject)Response(root, 0).DeepClone();
                duplicate["id"] = Guid.NewGuid().ToString("D");
                Responses(root).Add(duplicate);
            }),
            ("unknown response field", root => Response(root, 0)["fieldDefinitionId"] = Guid.NewGuid().ToString("D")),
            ("unknown response type", root => Response(root, 0)["type"] = "Unknown"),
            ("noncanonical response type", root => Response(root, 0)["type"] = "checkbox"),
            ("mismatched response type", root => ResponseOfType(root, "Checkbox")["type"] = "Duration"),
            ("false hasValue with data", root => Response(root, 0)["hasValue"] = false),
            ("missing checkbox value", root => ResponseOfType(root, "Checkbox")["booleanValue"] = null),
            ("checkbox with another scalar", root => ResponseOfType(root, "Checkbox")["integerValue"] = 10),
            ("negative duration", root => ResponseOfType(root, "Duration")["integerValue"] = -1),
            ("duration with boolean scalar", root => ResponseOfType(root, "Duration")["booleanValue"] = true),
            ("missing text scalar", root => ResponseOfType(root, "Text")["textValue"] = null),
            ("text with boolean scalar", root => ResponseOfType(root, "Text")["booleanValue"] = true)
        ];

        foreach ((string name, Action<JsonObject> mutate) in invalidBackups)
        {
            JsonObject root = JsonNode.Parse(json)!.AsObject();
            mutate(root);
            using MemoryStream invalid = new(Encoding.UTF8.GetBytes(root.ToJsonString()));

            Exception? exception = Record.Exception(() => _service.ImportJson(invalid));
            Assert.True(
                exception is InvalidDataException,
                $"Case '{name}' should throw {nameof(InvalidDataException)}, but threw {exception?.GetType().Name ?? "no exception"}.");
            Assert.False(string.IsNullOrWhiteSpace(exception!.Message), $"Case '{name}' should report why the backup is invalid.");
            Assert.Contains(_trackerRepository.GetAll(), tracker => tracker.Id == preserved.Id);
            Assert.Equal(1, _entryRepository.GetByTrackerId(preserved.Id).Count);
        }
    }

    [Fact]
    public void ImportJson_ShouldAllowAnEmptyBackupAndRejectNullOrUnreadableStreams()
    {
        Assert.Throws<ArgumentNullException>(() => _service.ImportJson(null!));
        Assert.Throws<ArgumentNullException>(() => _service.ExportJson(null!));
        Assert.Throws<ArgumentNullException>(() => _service.ExportCsv(null!));

        using MemoryStream unreadable = new(new byte[] { 1, 2, 3 }, writable: false);
        unreadable.Dispose();
        Assert.Throws<ArgumentException>(() => _service.ImportJson(unreadable));

        using MemoryStream unwritableJson = new(new byte[] { 1, 2, 3 }, writable: false);
        Assert.Throws<ArgumentException>(() => _service.ExportJson(unwritableJson));
        using MemoryStream unwritableCsv = new(new byte[] { 1, 2, 3 }, writable: false);
        Assert.Throws<ArgumentException>(() => _service.ExportCsv(unwritableCsv));

        Tracker tracker = new("Will be removed");
        _trackerRepository.Add(tracker);
        using MemoryStream emptyBackup = new(Encoding.UTF8.GetBytes("{\"formatVersion\":1,\"trackers\":[]}"));
        _service.ImportJson(emptyBackup);
        Assert.Empty(_trackerRepository.GetAll());

        using MemoryStream nullBackup = new(Encoding.UTF8.GetBytes("null"));
        Assert.Throws<InvalidDataException>(() => _service.ImportJson(nullBackup));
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
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}