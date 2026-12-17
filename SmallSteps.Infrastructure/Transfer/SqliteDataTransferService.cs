// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Infrastructure.Transfer;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SmallSteps.Application.Abstractions;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Responses;
using SmallSteps.Domain.Trackers;
using SmallSteps.Infrastructure.Persistence;

/// <summary>
/// Exports SmallSteps data and restores a complete JSON backup.
/// CSV is intended for spreadsheets; JSON is the lossless, restorable format.
/// </summary>
public sealed class SqliteDataTransferService
{
    private const int CurrentBackupFormatVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly ITrackerRepository _trackerRepository;
    private readonly IEntryRepository _entryRepository;

    public SqliteDataTransferService(
        SqliteConnectionFactory connectionFactory,
        ITrackerRepository trackerRepository,
        IEntryRepository entryRepository)
    {
        _connectionFactory = connectionFactory
            ?? throw new ArgumentNullException(nameof(connectionFactory));
        _trackerRepository = trackerRepository
            ?? throw new ArgumentNullException(nameof(trackerRepository));
        _entryRepository = entryRepository
            ?? throw new ArgumentNullException(nameof(entryRepository));
    }

    /// <summary>
    /// Writes a complete, restorable JSON backup to the destination stream.
    /// </summary>
    public void ExportJson(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The destination stream must be writable.", nameof(destination));
        }

        BackupDocument document = BuildBackupDocument();
        JsonSerializer.Serialize(destination, document, JsonOptions);
    }

    /// <summary>
    /// Writes a spreadsheet-oriented CSV containing every tracker and entry.
    /// The JSON format should be used for a lossless restore.
    /// </summary>
    public void ExportCsv(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The destination stream must be writable.", nameof(destination));
        }

        List<(Tracker Tracker, IReadOnlyList<Entry> Entries)> data = LoadData();
        List<FieldDefinition> allFields = data
            .SelectMany(item => item.Tracker.Fields)
            .DistinctBy(field => field.Id)
            .ToList();

        using StreamWriter writer = new(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            bufferSize: 1024,
            leaveOpen: true);

        List<string> headers =
        [
            "RecordType",
            "TrackerId",
            "TrackerName",
            "TrackerIcon",
            "TrackerDescription",
            "IsArchived",
            "TrackerFields",
            "EntryId",
            "DateUtc"
        ];

        headers.AddRange(allFields.Select(field =>
            $"Field:{field.Id:D}:{field.Name} ({field.Type})"));
        WriteCsvRow(writer, headers);

        foreach ((Tracker tracker, IReadOnlyList<Entry> entries) in data)
        {
            HashSet<Guid> trackerFieldIds = tracker.Fields
                .Select(field => field.Id)
                .ToHashSet();

            if (entries.Count == 0)
            {
                List<string> trackerRow = BuildTrackerCsvPrefix(tracker, "Tracker");
                trackerRow.Add(string.Empty); // EntryId
                trackerRow.Add(string.Empty); // DateUtc
                trackerRow.AddRange(Enumerable.Repeat(string.Empty, allFields.Count));
                WriteCsvRow(writer, trackerRow);
                continue;
            }

            foreach (Entry entry in entries)
            {
                Dictionary<Guid, Response> responses = entry.Responses
                    .ToDictionary(response => response.FieldDefinitionId);

                List<string> row = BuildTrackerCsvPrefix(tracker, "Entry");
                row.Add(entry.Id.ToString("D"));
                row.Add(entry.Date.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));

                foreach (FieldDefinition field in allFields)
                {
                    if (!trackerFieldIds.Contains(field.Id)
                        || !responses.TryGetValue(field.Id, out Response? response)
                        || response is null
                        || !response.TryGetValue(out object? value)
                        || value is null)
                    {
                        row.Add(string.Empty);
                        continue;
                    }

                    row.Add(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
                }

                WriteCsvRow(writer, row);
            }
        }

        writer.Flush();
    }

    /// <summary>
    /// Replaces all current tracker data with a validated JSON backup.
    /// The delete and insert operations are one SQLite transaction.
    /// </summary>
    public void ImportJson(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException("The source stream must be readable.", nameof(source));
        }

        BackupDocument document = JsonSerializer.Deserialize<BackupDocument>(source, JsonOptions)
            ?? throw new InvalidDataException("The selected file does not contain a SmallSteps backup.");

        ValidateBackup(document);

        using SqliteConnection connection = _connectionFactory.CreateConnection();
        connection.Open();

        using SqliteTransaction transaction = connection.BeginTransaction();

        Execute(connection, transaction, "DELETE FROM Responses;");
        Execute(connection, transaction, "DELETE FROM Entries;");
        Execute(connection, transaction, "DELETE FROM FieldDefinitions;");
        Execute(connection, transaction, "DELETE FROM Trackers;");

        foreach (TrackerBackup tracker in document.Trackers)
        {
            InsertTracker(connection, transaction, tracker);

            foreach (FieldBackup field in tracker.Fields)
            {
                InsertField(connection, transaction, tracker.Id, field);
            }

            foreach (EntryBackup entry in tracker.Entries)
            {
                InsertEntry(connection, transaction, tracker.Id, entry);

                foreach (ResponseBackup response in entry.Responses)
                {
                    InsertResponse(connection, transaction, tracker.Id, entry.Id, response);
                }
            }
        }

        transaction.Commit();
    }

    private BackupDocument BuildBackupDocument()
    {
        BackupDocument document = new()
        {
            FormatVersion = CurrentBackupFormatVersion,
            ExportedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
        };

        foreach ((Tracker tracker, IReadOnlyList<Entry> entries) in LoadData())
        {
            TrackerBackup trackerBackup = new()
            {
                Id = tracker.Id,
                Name = tracker.Name,
                Icon = tracker.Icon,
                Description = tracker.Description,
                IsArchived = tracker.IsArchived,
                Fields = tracker.Fields
                    .OrderBy(field => field.DisplayOrder)
                    .Select(field => new FieldBackup
                    {
                        Id = field.Id,
                        Name = field.Name,
                        Type = field.Type.ToString(),
                        DisplayOrder = field.DisplayOrder
                    })
                    .ToList()
            };

            foreach (Entry entry in entries)
            {
                EntryBackup entryBackup = new()
                {
                    Id = entry.Id,
                    DateUtc = entry.Date.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
                };

                foreach (Response response in entry.Responses)
                {
                    ResponseBackup responseBackup = new()
                    {
                        Id = response.Id,
                        FieldDefinitionId = response.FieldDefinitionId,
                        Type = response.Type.ToString(),
                        HasValue = response.TryGetValue(out object? value)
                    };

                    if (responseBackup.HasValue)
                    {
                        switch (response.Type)
                        {
                            case FieldType.Checkbox:
                                responseBackup.BooleanValue = (bool)value!;
                                break;
                            case FieldType.Duration:
                                responseBackup.IntegerValue = (int)value!;
                                break;
                            case FieldType.Text:
                                responseBackup.TextValue = (string)value!;
                                break;
                            default:
                                throw new InvalidDataException("The database contains an unsupported field type.");
                        }
                    }

                    entryBackup.Responses.Add(responseBackup);
                }

                trackerBackup.Entries.Add(entryBackup);
            }

            document.Trackers.Add(trackerBackup);
        }

        return document;
    }

    private List<(Tracker Tracker, IReadOnlyList<Entry> Entries)> LoadData()
    {
        List<(Tracker Tracker, IReadOnlyList<Entry> Entries)> data = [];

        foreach (Tracker tracker in _trackerRepository.GetAll())
        {
            data.Add((tracker, _entryRepository.GetByTrackerId(tracker.Id)));
        }

        return data;
    }

    private static List<string> BuildTrackerCsvPrefix(Tracker tracker, string recordType)
    {
        return
        [
            recordType,
            tracker.Id.ToString("D"),
            tracker.Name,
            tracker.Icon,
            tracker.Description,
            tracker.IsArchived ? "true" : "false",
            string.Join("; ", tracker.Fields
                .OrderBy(field => field.DisplayOrder)
                .Select(field => $"{field.Name} ({field.Type})"))
        ];
    }

    private static void WriteCsvRow(StreamWriter writer, IReadOnlyList<string> values)
    {
        writer.WriteLine(string.Join(",", values.Select(EscapeCsv)));
    }

    private static string EscapeCsv(string value)
    {
        // Prefix formula-like text (even after leading whitespace) before it reaches a spreadsheet.
        int firstNonWhitespace = 0;
        while (firstNonWhitespace < value.Length && char.IsWhiteSpace(value[firstNonWhitespace]))
        {
            firstNonWhitespace++;
        }

        bool couldBeFormula = firstNonWhitespace < value.Length
            && value[firstNonWhitespace] is '=' or '+' or '-' or '@';
        string safeValue = couldBeFormula ? "'" + value : value;

        return '"' + safeValue.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
    }

    private static void ValidateBackup(BackupDocument document)
    {
        if (document.FormatVersion != CurrentBackupFormatVersion)
        {
            throw new InvalidDataException(
                $"Backup format version {document.FormatVersion} is not supported.");
        }

        if (document.Trackers is null)
        {
            throw new InvalidDataException("The backup is missing its tracker collection.");
        }

        HashSet<Guid> trackerIds = [];
        HashSet<Guid> fieldIds = [];
        HashSet<Guid> entryIds = [];
        HashSet<Guid> responseIds = [];

        foreach (TrackerBackup tracker in document.Trackers)
        {
            if (tracker is null
                || tracker.Id == Guid.Empty
                || !trackerIds.Add(tracker.Id)
                || string.IsNullOrWhiteSpace(tracker.Name)
                || tracker.Icon is null
                || tracker.Description is null
                || tracker.Fields is null
                || tracker.Entries is null)
            {
                throw new InvalidDataException("The backup contains an invalid or duplicate tracker.");
            }

            Dictionary<Guid, FieldBackup> fieldsById = [];
            foreach (FieldBackup field in tracker.Fields)
            {
                if (field is null
                    || field.Id == Guid.Empty
                    || !fieldIds.Add(field.Id)
                    || string.IsNullOrWhiteSpace(field.Name)
                    || field.DisplayOrder < 0
                    || !TryParseFieldType(field.Type, out _))
                {
                    throw new InvalidDataException("The backup contains an invalid or duplicate field.");
                }

                fieldsById.Add(field.Id, field);
            }

            foreach (EntryBackup entry in tracker.Entries)
            {
                if (entry is null
                    || entry.Id == Guid.Empty
                    || !entryIds.Add(entry.Id)
                    || string.IsNullOrWhiteSpace(entry.DateUtc)
                    || !DateTimeOffset.TryParse(
                        entry.DateUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AllowWhiteSpaces,
                        out _)
                    || entry.Responses is null)
                {
                    throw new InvalidDataException("The backup contains an invalid or duplicate entry.");
                }

                HashSet<Guid> responseFieldIds = [];
                foreach (ResponseBackup response in entry.Responses)
                {
                    if (response is null
                        || response.Id == Guid.Empty
                        || !responseIds.Add(response.Id)
                        || !responseFieldIds.Add(response.FieldDefinitionId)
                        || !fieldsById.TryGetValue(response.FieldDefinitionId, out FieldBackup? field)
                        || field is null
                        || !TryParseFieldType(response.Type, out FieldType responseType)
                        || !Enum.TryParse(field.Type, ignoreCase: false, out FieldType fieldType)
                        || responseType != fieldType
                        || !HasValidResponseValue(response))
                    {
                        throw new InvalidDataException("The backup contains an invalid response.");
                    }
                }
            }
        }
    }

    private static bool HasValidResponseValue(ResponseBackup response)
    {
        int populatedValues =
            (response.BooleanValue.HasValue ? 1 : 0)
            + (response.IntegerValue.HasValue ? 1 : 0)
            + (response.TextValue is not null ? 1 : 0);

        if (!response.HasValue)
        {
            return populatedValues == 0;
        }

        return response.Type switch
        {
            nameof(FieldType.Checkbox) => response.BooleanValue.HasValue
                && response.IntegerValue is null
                && response.TextValue is null,
            nameof(FieldType.Duration) => response.IntegerValue is >= 0
                && response.BooleanValue is null
                && response.TextValue is null,
            nameof(FieldType.Text) => response.TextValue is not null
                && response.BooleanValue is null
                && response.IntegerValue is null,
            _ => false
        };
    }

    private static bool TryParseFieldType(string? value, out FieldType fieldType)
    {
        return Enum.TryParse(value, ignoreCase: false, out fieldType)
            && Enum.IsDefined(fieldType)
            && string.Equals(value, fieldType.ToString(), StringComparison.Ordinal);
    }

    private static void InsertTracker(
        SqliteConnection connection,
        SqliteTransaction transaction,
        TrackerBackup tracker)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO Trackers (Id, Name, IsArchived, Icon, Description) "
            + "VALUES ($id, $name, $isArchived, $icon, $description);";
        command.Parameters.AddWithValue("$id", tracker.Id.ToString("D"));
        command.Parameters.AddWithValue("$name", tracker.Name);
        command.Parameters.AddWithValue("$isArchived", tracker.IsArchived ? 1 : 0);
        command.Parameters.AddWithValue("$icon", tracker.Icon);
        command.Parameters.AddWithValue("$description", tracker.Description);
        command.ExecuteNonQuery();
    }

    private static void InsertField(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid trackerId,
        FieldBackup field)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO FieldDefinitions (Id, TrackerId, Name, FieldType, DisplayOrder) "
            + "VALUES ($id, $trackerId, $name, $fieldType, $displayOrder);";
        command.Parameters.AddWithValue("$id", field.Id.ToString("D"));
        command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
        command.Parameters.AddWithValue("$name", field.Name);
        command.Parameters.AddWithValue("$fieldType", field.Type);
        command.Parameters.AddWithValue("$displayOrder", field.DisplayOrder);
        command.ExecuteNonQuery();
    }

    private static void InsertEntry(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid trackerId,
        EntryBackup entry)
    {
        DateTimeOffset date = DateTimeOffset.Parse(
            entry.DateUtc,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces).ToUniversalTime();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO Entries (Id, TrackerId, DateUtc) VALUES ($id, $trackerId, $dateUtc);";
        command.Parameters.AddWithValue("$id", entry.Id.ToString("D"));
        command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
        command.Parameters.AddWithValue("$dateUtc", date.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    private static void InsertResponse(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid trackerId,
        Guid entryId,
        ResponseBackup response)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO Responses "
            + "(Id, EntryId, TrackerId, FieldDefinitionId, FieldType, ValueBoolean, ValueInteger, ValueText) "
            + "VALUES ($id, $entryId, $trackerId, $fieldId, $fieldType, $boolean, $integer, $text);";
        command.Parameters.AddWithValue("$id", response.Id.ToString("D"));
        command.Parameters.AddWithValue("$entryId", entryId.ToString("D"));
        command.Parameters.AddWithValue("$trackerId", trackerId.ToString("D"));
        command.Parameters.AddWithValue("$fieldId", response.FieldDefinitionId.ToString("D"));
        command.Parameters.AddWithValue("$fieldType", response.Type);
        command.Parameters.AddWithValue("$boolean", response.BooleanValue.HasValue
            ? (object)(response.BooleanValue.Value ? 1 : 0)
            : DBNull.Value);
        command.Parameters.AddWithValue("$integer", response.IntegerValue.HasValue
            ? (object)response.IntegerValue.Value
            : DBNull.Value);
        command.Parameters.AddWithValue("$text", response.TextValue is not null
            ? (object)response.TextValue
            : DBNull.Value);
        command.ExecuteNonQuery();
    }

    private static void Execute(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string commandText)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = commandText;
        command.ExecuteNonQuery();
    }

    private sealed class BackupDocument
    {
        public BackupDocument() { }
        public int FormatVersion { get; set; }
        public string ExportedAtUtc { get; set; } = string.Empty;
        public List<TrackerBackup> Trackers { get; set; } = [];
    }

    private sealed class TrackerBackup
    {
        public TrackerBackup() { }
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsArchived { get; set; }
        public List<FieldBackup> Fields { get; set; } = [];
        public List<EntryBackup> Entries { get; set; } = [];
    }

    private sealed class FieldBackup
    {
        public FieldBackup() { }
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
    }

    private sealed class EntryBackup
    {
        public EntryBackup() { }
        public Guid Id { get; set; }
        public string DateUtc { get; set; } = string.Empty;
        public List<ResponseBackup> Responses { get; set; } = [];
    }

    private sealed class ResponseBackup
    {
        public ResponseBackup() { }
        public Guid Id { get; set; }
        public Guid FieldDefinitionId { get; set; }
        public string Type { get; set; } = string.Empty;
        public bool HasValue { get; set; }
        public bool? BooleanValue { get; set; }
        public int? IntegerValue { get; set; }
        public string? TextValue { get; set; }
    }
}
