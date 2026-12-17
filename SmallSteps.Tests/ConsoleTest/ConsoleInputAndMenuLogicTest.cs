// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.ConsoleTest;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SmallSteps.Application.Abstractions;
using SmallSteps.Console;
using SmallSteps.Application.Entries;
using SmallSteps.Application.Trackers;
using SmallSteps.Console.ConsoleUI;
using SmallSteps.Console.Storage;
using SmallSteps.Domain.Entries;
using SmallSteps.Domain.Fields;
using SmallSteps.Domain.Responses;
using SmallSteps.Domain.Trackers;

public sealed class ConsoleInputAndMenuLogicTest
{
    [Fact]
    public void ConsoleProgram_ShouldInitializeRepositoriesAndExit()
    {
        Assert.Throws<ArgumentException>(() => Program.Run(string.Empty));

        string root = Path.Combine(Path.GetTempPath(), "SmallSteps.ConsoleProgram", Guid.NewGuid().ToString("N"));
        try
        {
            string databasePath = Path.Combine(root, "nested", "smallsteps.db");
            WithConsoleInput("0\n", () =>
            {
                Program.Run(databasePath);
                return true;
            });
            Assert.True(File.Exists(databasePath));

            FieldInfo pathProvider = typeof(Program).GetField(
                "_localApplicationDataPathProvider",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            Func<string> originalProvider = (Func<string>)pathProvider.GetValue(null)!;
            try
            {
                pathProvider.SetValue(null, new Func<string>(() => root));
                WithConsoleInput("0\n", () =>
                {
                    Program.Main([]);
                    return true;
                });
                Assert.True(File.Exists(Path.Combine(root, "SmallSteps", "smallsteps.db")));
            }
            finally
            {
                pathProvider.SetValue(null, originalProvider);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void ConsoleApp_ShouldValidateConstructorAndHandleNavigationInvalidAndExitInput()
    {
        Assert.Throws<ArgumentNullException>(() => new ConsoleApp(null!));

        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        (ConsoleApp app, TrackerMenu menu) = CreateApp(trackers, entries);

        WithConsoleInput("invalid\n1\n0\n0\n", () =>
        {
            app.Run();
            return true;
        });

        Assert.False(menu is null);

        ConsoleApp nullInputApp = CreateApp(trackers, entries).app;
        WithConsoleInput(string.Empty, () =>
        {
            nullInputApp.Run();
            return true;
        });

        ConsoleApp navigationApp = CreateApp(trackers, entries).app;
        WithConsoleInput("1\n0\n0\n", () =>
        {
            navigationApp.Run();
            return true;
        });
    }

    [Fact]
    public void ConsoleScreen_ShouldIgnoreIoFailuresWhileClearing()
    {
        Type consoleScreen = typeof(ConsoleApp).Assembly.GetType(
            "SmallSteps.Console.ConsoleUI.ConsoleScreen",
            throwOnError: true)!;
        MethodInfo clear = consoleScreen.GetMethod(
            "Clear",
            BindingFlags.Static | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(Action), typeof(Action), typeof(Action<string>)],
            modifiers: null)!;
        string? output = null;
        Action throwIo = () => throw new IOException("Console is redirected.");

        clear.Invoke(null, [throwIo, throwIo, new Action<string>(value => output = value)]);

        Assert.Equal("\u001b[H\u001b[2J\u001b[3J", output);

        int clearCalls = 0;
        int cursorCalls = 0;
        clear.Invoke(null,
        [
            new Action(() => clearCalls++),
            new Action(() => cursorCalls++),
            new Action<string>(value => output = value)
        ]);
        Assert.Equal(1, clearCalls);
        Assert.Equal(1, cursorCalls);
    }

    [Fact]
    public void ConsoleMenus_ShouldCoverEmptyHistoryAndFailureMessages()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        Tracker tracker = new("Console failures");
        trackers.Add(tracker);
        Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
        entries.Add(entry);

        EntryMenu entryMenu = new(
            new AddEntryUseCase(new ThrowingTrackerRepository(new ArgumentException("bad tracker")), entries),
            new UpdateEntryUseCase(new ThrowingTrackerRepository(new ArgumentException("bad tracker")), entries));

        WithConsoleInput("\n\n", () =>
        {
            entryMenu.AddEntry(tracker);
            return true;
        });
        WithConsoleInput("\n\n", () =>
        {
            entryMenu.EditEntry(entry, tracker);
            return true;
        });

        EntryDetailMenu detailMenu = new(
            new EntryMenu(new AddEntryUseCase(trackers, entries), new UpdateEntryUseCase(trackers, entries)),
            new DeleteEntryUseCase(trackers, new NonDeletingEntryRepository(entry)));
        bool deleteFailed = WithConsoleInput("y\n\n", () =>
            InvokeInstance<bool>(detailMenu, "DeleteEntry", entry, tracker));
        Assert.False(deleteFailed);

        HistoryMenu historyMenu = new(
            new GetTrackerHistoryUseCase(trackers, new InMemoryEntryRepository()),
            detailMenu);
        WithConsoleInput("\n", () =>
        {
            historyMenu.ShowHistory(tracker);
            return true;
        });
    }

    [Fact]
    public void TrackerMenu_Run_ShouldCoverListsDetailsCreationAndInvalidSelections()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        (_, TrackerMenu menu) = CreateApp(trackers, entries);

        WithConsoleInput("1\n0\n2\n0\n3\n\n\n0\n", () =>
        {
            menu.Run();
            return true;
        });

        Assert.Empty(trackers.GetAll());

        WithConsoleInput("3\nCreated by console\nName\n1\n\n\n0\n", () =>
        {
            menu.Run();
            return true;
        });
        Assert.Contains(trackers.GetAll(), tracker => tracker.Name == "Created by console");

        WithConsoleInput("invalid\n0\n", () =>
        {
            menu.Run();
            return true;
        });

        Tracker tracker = new("Daily", "✨", "Description");
        tracker.AddField(new FieldDefinition("Completed", FieldType.Checkbox, 0));
        tracker.AddField(new FieldDefinition("Minutes", FieldType.Duration, 1));
        tracker.AddField(new FieldDefinition("Notes", FieldType.Text, 2));
        trackers.Add(tracker);

        WithConsoleInput(
            "1\ninvalid\n1\ninvalid\n0\n0\n2\n1\n1\nn\n0\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput(
            "1\n1\n1\n\ny\n30\nnotes\n\n0\n0\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        Assert.False(tracker.IsArchived);

        WithConsoleInput("1\n2\n3\nRenamed via menu\n\n0\n0\n0\n", () =>
        {
            menu.Run();
            return true;
        });
        Assert.Equal("Renamed via menu", tracker.Name);
    }

    [Fact]
    public void ConsoleMenus_ShouldCoverCreationArchiveRestoreAndExceptionCatches()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        (_, TrackerMenu menu) = CreateApp(trackers, entries);

        WithConsoleInput(
            "3\n\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput(
            "3\n\nField\n1\n\n\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput(
            "3\nBlank\n\n\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput("3\n", () =>
        {
            menu.Run();
            return true;
        });

        WithConsoleInput(
            "3\nCancelled\nCancelled field\n0\n\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput(
            "3\nSuccess\nDone\n1\n\n\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        Tracker tracker = Assert.Single(trackers.GetAll());

        WithConsoleInput(
            "1\n1\n1\ny\n30\n\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput(
            "1\n1\n4\ny\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        Assert.True(tracker.IsArchived);

        WithConsoleInput(
            "2\n1\n2\nNew name\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        WithConsoleInput(
            "2\n1\n3\ny\n0\n",
            () =>
            {
                menu.Run();
                return true;
            });

        Assert.False(tracker.IsArchived);
    }

    [Fact]
    public void TrackerMenu_ShouldCoverActiveAndArchivedHistoryActions()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        TrackerMenu menu = CreateApp(trackers, entries).menu;
        Tracker tracker = new("History actions");
        tracker.AddField(new FieldDefinition("Notes", FieldType.Text, 0));
        trackers.Add(tracker);
        entries.Add(new Entry(tracker.Id, DateTimeOffset.UtcNow));

        WithConsoleInput("1\n1\n2\n0\n0\n0\n", () =>
        {
            menu.Run();
            return true;
        });

        tracker.Archive();
        trackers.Update(tracker);
        WithConsoleInput("2\n1\n1\n0\n0\n0\n", () =>
        {
            menu.Run();
            return true;
        });
    }

    [Fact]
    public void EntryMenu_ShouldCoverUnknownTrackerAndMissingEntryFailures()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        AddEntryUseCase add = new(trackers, entries);
        UpdateEntryUseCase update = new(trackers, entries);
        EntryMenu menu = new(add, update);

        Tracker unknown = new("Unknown", "✨", "No repository record");
        unknown.AddField(new FieldDefinition("Notes", FieldType.Text, 0));

        WithConsoleInput("2026-12-17\nanswer\n\n", () =>
        {
            menu.AddEntry(unknown);
            return true;
        });

        Tracker tracker = new("With field");
        FieldDefinition field = new("Notes", FieldType.Text, 0);
        tracker.AddField(field);
        trackers.Add(tracker);

        Entry missingEntry = new(tracker.Id, DateTimeOffset.UtcNow);
        entries.Add(missingEntry);

        WithConsoleInput("2026-12-18\n1\nnew value\n\n", () =>
        {
            menu.EditEntry(missingEntry, tracker);
            return true;
        });

        entries.Remove(missingEntry.Id);

        Entry unknownEntry = new(tracker.Id, DateTimeOffset.UtcNow);
        WithConsoleInput("2026-12-18\n1\nnew value\n\n", () =>
        {
            menu.EditEntry(unknownEntry, tracker);
            return true;
        });
    }

    [Fact]
    public void HistoryAndEntryMenus_ShouldCoverPublicAddEditAndDetailFlows()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        CreateTrackerUseCase create = new(trackers);
        GetAllTrackersUseCase getAll = new(trackers);
        RenameTrackerUseCase rename = new(trackers);
        ArchiveTrackerUseCase archive = new(trackers);
        RestoreTrackerUseCase restore = new(trackers);
        AddEntryUseCase addEntry = new(trackers, entries);
        UpdateEntryUseCase updateEntry = new(trackers, entries);
        GetTrackerHistoryUseCase historyUseCase = new(trackers, entries);
        DeleteEntryUseCase deleteEntry = new(trackers, entries);
        EntryMenu entryMenu = new(addEntry, updateEntry);
        EntryDetailMenu detailMenu = new(entryMenu, deleteEntry);
        HistoryMenu historyMenu = new(historyUseCase, detailMenu);

        Tracker tracker = create.Execute(
            "Workflow",
            "✨",
            "Test tracker",
            [
                new FieldDefinition("Completed", FieldType.Checkbox, 0),
                new FieldDefinition("Minutes", FieldType.Duration, 1),
                new FieldDefinition("Notes", FieldType.Text, 2)
            ]);

        WithConsoleInput(
            "2026-12-17\ny\n30\nPublic notes\n",
            () =>
            {
                entryMenu.AddEntry(tracker);
                return true;
            });

        WithConsoleInput("\n2\n0\n1\n\n\n", () =>
        {
            entryMenu.EditEntry(entries.GetByTrackerId(tracker.Id).Single(), tracker);
            return true;
        });

        Entry entry = Assert.Single(entries.GetByTrackerId(tracker.Id));

        WithConsoleInput(
            "2026-12-18\n1\nn\n1\n45\n1\nUpdated notes\n",
            () =>
            {
                entryMenu.EditEntry(entry, tracker);
                return true;
            });

        WithConsoleInput("invalid\n0\n", () =>
        {
            historyMenu.ShowHistory(tracker);
            return true;
        });

        WithConsoleInput("1\n2\nn\n\n0\n0\n", () =>
        {
            historyMenu.ShowHistory(tracker);
            return true;
        });

        WithConsoleInput("0\n", () =>
        {
            detailMenu.ShowDetails(entry, tracker);
            return true;
        });

        WithConsoleInput("1\n\n0\n0\n0\n\n0\n", () =>
        {
            detailMenu.ShowDetails(entry, tracker);
            return true;
        });

        WithConsoleInput("2\nn\n\n0\n", () =>
        {
            detailMenu.ShowDetails(entry, tracker);
            return true;
        });

        WithConsoleInput("invalid\n0\n", () =>
        {
            detailMenu.ShowDetails(entry, tracker);
            return true;
        });

        WithConsoleInput("2\ny\n\n", () =>
        {
            detailMenu.ShowDetails(entry, tracker);
            return true;
        });
    }

    [Fact]
    public void EntryMenu_ShouldParseCheckboxDurationAndTextAnswers()
    {
        FieldDefinition checkbox = new("Completed", FieldType.Checkbox, 0);
        FieldDefinition duration = new("Duration", FieldType.Duration, 1);
        FieldDefinition text = new("Notes", FieldType.Text, 2);

        (bool success, object? answer) = InvokeAnswer(checkbox, "invalid\ny\n");
        Assert.True(success);
        Assert.Equal(true, answer);

        (success, answer) = InvokeAnswer(checkbox, "n\n");
        Assert.True(success);
        Assert.Equal(false, answer);

        (success, answer) = InvokeAnswer(checkbox, "\n");
        Assert.False(success);
        Assert.Null(answer);

        (success, answer) = InvokeAnswer(checkbox, string.Empty);
        Assert.False(success);
        Assert.Null(answer);

        FieldDefinition unsupported = new("Unsupported", FieldType.Text, 0);
        typeof(FieldDefinition)
            .GetField("_type", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(unsupported, (FieldType)999);
        TargetInvocationException unsupportedType = Assert.Throws<TargetInvocationException>(
            () => InvokeAnswer(unsupported, string.Empty));
        Assert.IsType<ArgumentOutOfRangeException>(unsupportedType.InnerException);

        (success, answer) = InvokeAnswer(duration, "-1\n0\n");
        Assert.True(success);
        Assert.Equal(0, answer);

        (success, answer) = InvokeAnswer(duration, "not a number\n30\n");
        Assert.True(success);
        Assert.Equal(30, answer);

        (success, answer) = InvokeAnswer(duration, "\n");
        Assert.False(success);
        Assert.Null(answer);

        (success, answer) = InvokeAnswer(duration, string.Empty);
        Assert.False(success);
        Assert.Null(answer);

        (success, answer) = InvokeAnswer(text, "some notes\n");
        Assert.True(success);
        Assert.Equal("some notes", answer);

        (success, answer) = InvokeAnswer(text, "   \n");
        Assert.False(success);
        Assert.Null(answer);
    }

    [Fact]
    public void EntryMenu_ShouldReadEntryAndUpdatedDatesAndEditChoices()
    {
        DateTimeOffset today = WithConsoleInput("\n", () => InvokeStatic<DateTimeOffset>(typeof(EntryMenu), "ReadEntryDate"));
        Assert.InRange(today, DateTimeOffset.Now.AddMinutes(-1), DateTimeOffset.Now.AddMinutes(1));

        DateTimeOffset parsed = WithConsoleInput("not a date\n2026-12-01\n", () => InvokeStatic<DateTimeOffset>(typeof(EntryMenu), "ReadEntryDate"));
        Assert.Equal(new DateOnly(2026, 12, 1), DateOnly.FromDateTime(parsed.LocalDateTime));

        DateTimeOffset current = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset unchanged = WithConsoleInput("\n", () => InvokeStatic<DateTimeOffset>(typeof(EntryMenu), "ReadUpdatedEntryDate", current));
        Assert.Equal(current, unchanged);

        DateTimeOffset revised = WithConsoleInput("invalid\n2026-12-02\n", () => InvokeStatic<DateTimeOffset>(typeof(EntryMenu), "ReadUpdatedEntryDate", current));
        Assert.Equal(new DateOnly(2026, 12, 2), DateOnly.FromDateTime(revised.LocalDateTime));

        FieldDefinition field = new("Notes", FieldType.Text, 0);
        int choice = WithConsoleInput("x\n2\n", () => InvokeStatic<int>(typeof(EntryMenu), "ReadEditChoice", field));
        Assert.Equal(2, choice);
        Assert.Equal(0, WithConsoleInput("\n", () => InvokeStatic<int>(typeof(EntryMenu), "ReadEditChoice", field)));
    }

    [Fact]
    public void TrackerMenu_ShouldParseEachFieldTypeAndCancellation()
    {
        AssertFieldType("invalid\n1\n", FieldType.Checkbox);
        AssertFieldType("2\n", FieldType.Duration);
        AssertFieldType("3\n", FieldType.Text);

        Assert.False(WithConsoleInput("0\n", InvokeFieldType).Success);
        Assert.False(WithConsoleInput(string.Empty, InvokeFieldType).Success);
    }

    [Fact]
    public void EntryDetailMenu_ShouldFormatMissingAndTypedResponseValues()
    {
        Tracker tracker = new("Response formatting");
        FieldDefinition checkbox = new("Completed", FieldType.Checkbox, 0);
        FieldDefinition duration = new("Duration", FieldType.Duration, 1);
        FieldDefinition text = new("Notes", FieldType.Text, 2);
        FieldDefinition unanswered = new("Mood", FieldType.Text, 3);
        FieldDefinition checkedField = new("Checked", FieldType.Checkbox, 4);
        FieldDefinition missing = new("Missing", FieldType.Text, 5);
        tracker.AddField(checkbox);
        tracker.AddField(duration);
        tracker.AddField(text);
        tracker.AddField(unanswered);
        tracker.AddField(checkedField);
        tracker.AddField(missing);
        Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);

        Response checkboxResponse = new(entry, tracker, checkbox);
        checkboxResponse.SetValue(false);
        Response checkedResponse = new(entry, tracker, checkedField);
        checkedResponse.SetValue(true);
        Response durationResponse = new(entry, tracker, duration);
        durationResponse.SetValue(25);
        Response textResponse = new(entry, tracker, text);
        textResponse.SetValue("notes");
        Response unansweredResponse = new(entry, tracker, unanswered);
        entry.AddResponse(checkboxResponse);
        entry.AddResponse(checkedResponse);
        entry.AddResponse(durationResponse);
        entry.AddResponse(textResponse);
        entry.AddResponse(unansweredResponse);

        Assert.Equal("No", InvokeStatic<string>(typeof(EntryDetailMenu), "GetResponseValue", entry, checkbox));
        Assert.Equal("Yes", InvokeStatic<string>(typeof(EntryDetailMenu), "GetResponseValue", entry, checkedField));
        Assert.Equal("25 minutes", InvokeStatic<string>(typeof(EntryDetailMenu), "GetResponseValue", entry, duration));
        Assert.Equal("notes", InvokeStatic<string>(typeof(EntryDetailMenu), "GetResponseValue", entry, text));
        Assert.Equal("Not answered", InvokeStatic<string>(typeof(EntryDetailMenu), "GetResponseValue", entry, unanswered));
        Assert.Equal("Not answered", InvokeStatic<string>(typeof(EntryDetailMenu), "GetResponseValue", entry, missing));
    }

    [Fact]
    public void EntryDetailMenu_DeleteEntry_ShouldConfirmCancelAndHandleMissingRecords()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        Tracker tracker = new("Delete from console");
        trackers.Add(tracker);
        Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
        entries.Add(entry);
        EntryMenu entryMenu = new(new AddEntryUseCase(trackers, entries), new UpdateEntryUseCase(trackers, entries));
        EntryDetailMenu detail = new(entryMenu, new DeleteEntryUseCase(trackers, entries));

        bool cancelled = WithConsoleInput("n\n\n", () => InvokeInstance<bool>(detail, "DeleteEntry", entry, tracker));
        Assert.False(cancelled);
        Assert.Single(entries.GetByTrackerId(tracker.Id));

        bool endOfInput = WithConsoleInput(string.Empty, () => InvokeInstance<bool>(detail, "DeleteEntry", entry, tracker));
        Assert.False(endOfInput);

        bool deleted = WithConsoleInput("y\n\n", () => InvokeInstance<bool>(detail, "DeleteEntry", entry, tracker));
        Assert.True(deleted);
        Assert.Empty(entries.GetByTrackerId(tracker.Id));

        bool missing = WithConsoleInput("y\n\n", () => InvokeInstance<bool>(detail, "DeleteEntry", entry, tracker));
        Assert.False(missing);
    }

    [Fact]
    public void TrackerMenu_ShouldCreateRenameArchiveAndRestoreTrackers()
    {
        InMemoryTrackerRepository trackers = new();
        InMemoryEntryRepository entries = new();
        CreateTrackerUseCase create = new(trackers);
        GetAllTrackersUseCase getAll = new(trackers);
        RenameTrackerUseCase rename = new(trackers);
        ArchiveTrackerUseCase archive = new(trackers);
        RestoreTrackerUseCase restore = new(trackers);
        DeleteEntryUseCase deleteEntry = new(trackers, entries);
        AddEntryUseCase addEntry = new(trackers, entries);
        UpdateEntryUseCase updateEntry = new(trackers, entries);
        GetTrackerHistoryUseCase historyUseCase = new(trackers, entries);
        EntryMenu entryMenu = new(addEntry, updateEntry);
        EntryDetailMenu entryDetail = new(entryMenu, deleteEntry);
        HistoryMenu history = new(historyUseCase, entryDetail);
        TrackerMenu menu = new(create, getAll, rename, archive, restore, entryMenu, history);

        Tracker created = create.Execute(
            "Daily log",
            "🗒️",
            string.Empty,
            [new FieldDefinition("Notes", FieldType.Text, 0)]);
        Assert.Single(trackers.GetAll());

        WithConsoleInput("Renamed\n\n", () => InvokeInstance<object?>(menu, "RenameTracker", created));
        Assert.Equal("Renamed", created.Name);

        WithConsoleInput(string.Empty, () => InvokeInstance<object?>(menu, "RenameTracker", created));
        Assert.Equal("Renamed", created.Name);

        WithConsoleInput("   \n\n", () => InvokeInstance<object?>(menu, "RenameTracker", created));
        Assert.Equal("Renamed", created.Name);

        bool archiveCancelled = WithConsoleInput("n\n\n", () => InvokeInstance<bool>(menu, "ArchiveTracker", created));
        Assert.False(archiveCancelled);
        Assert.False(created.IsArchived);

        bool archiveAtEndOfInput = WithConsoleInput(string.Empty, () => InvokeInstance<bool>(menu, "ArchiveTracker", created));
        Assert.False(archiveAtEndOfInput);

        bool archived = WithConsoleInput("y\n\n", () => InvokeInstance<bool>(menu, "ArchiveTracker", created));
        Assert.True(archived);
        Assert.True(created.IsArchived);

        bool restoreCancelled = WithConsoleInput("n\n\n", () => InvokeInstance<bool>(menu, "RestoreTracker", created));
        Assert.False(restoreCancelled);
        Assert.True(created.IsArchived);

        bool restoreAtEndOfInput = WithConsoleInput(string.Empty, () => InvokeInstance<bool>(menu, "RestoreTracker", created));
        Assert.False(restoreAtEndOfInput);

        bool restored = WithConsoleInput("y\n\n", () => InvokeInstance<bool>(menu, "RestoreTracker", created));
        Assert.True(restored);
        Assert.False(created.IsArchived);

        trackers.Remove(created.Id);
        WithConsoleInput("Missing\n\n", () => InvokeInstance<object?>(menu, "RenameTracker", created));
        bool archiveMissing = WithConsoleInput("y\n\n", () => InvokeInstance<bool>(menu, "ArchiveTracker", created));
        bool restoreMissing = WithConsoleInput("y\n\n", () => InvokeInstance<bool>(menu, "RestoreTracker", created));
        Assert.False(archiveMissing);
        Assert.False(restoreMissing);
        Assert.Empty(trackers.GetAll());
    }

    private static (ConsoleApp app, TrackerMenu menu) CreateApp(
        InMemoryTrackerRepository trackers,
        InMemoryEntryRepository entries)
    {
        CreateTrackerUseCase create = new(trackers);
        GetAllTrackersUseCase getAll = new(trackers);
        RenameTrackerUseCase rename = new(trackers);
        ArchiveTrackerUseCase archive = new(trackers);
        RestoreTrackerUseCase restore = new(trackers);
        AddEntryUseCase addEntry = new(trackers, entries);
        UpdateEntryUseCase updateEntry = new(trackers, entries);
        GetTrackerHistoryUseCase historyUseCase = new(trackers, entries);
        DeleteEntryUseCase deleteEntry = new(trackers, entries);
        EntryMenu entryMenu = new(addEntry, updateEntry);
        EntryDetailMenu detailMenu = new(entryMenu, deleteEntry);
        HistoryMenu historyMenu = new(historyUseCase, detailMenu);
        TrackerMenu menu = new(create, getAll, rename, archive, restore, entryMenu, historyMenu);
        return (new ConsoleApp(menu), menu);
    }

    private static (bool Success, object? Answer) InvokeAnswer(FieldDefinition field, string input)
    {
        return WithConsoleInput(input, () =>
        {
            object?[] parameters = [field, null];
            MethodInfo method = typeof(EntryMenu).GetMethod("TryReadAnswer", BindingFlags.NonPublic | BindingFlags.Static)!;
            bool success = (bool)method.Invoke(null, parameters)!;
            return (success, parameters[1]);
        });
    }

    private static void AssertFieldType(string input, FieldType expected)
    {
        (bool success, FieldType actual) = WithConsoleInput(input, InvokeFieldType);
        Assert.True(success);
        Assert.Equal(expected, actual);
    }

    private static (bool Success, FieldType FieldType) InvokeFieldType()
    {
        object?[] parameters = [null];
        MethodInfo method = typeof(TrackerMenu).GetMethod("TryReadFieldType", BindingFlags.NonPublic | BindingFlags.Static)!;
        bool success = (bool)method.Invoke(null, parameters)!;
        return (success, (FieldType)parameters[0]!);
    }

    private static T InvokeStatic<T>(Type type, string methodName, params object?[] arguments)
    {
        MethodInfo method = type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!;
        return (T)method.Invoke(null, arguments)!;
    }

    private static T InvokeInstance<T>(object instance, string methodName, params object?[] arguments)
    {
        MethodInfo method = instance.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance)!;
        object? result = method.Invoke(instance, arguments);
        return result is null ? default! : (T)result;
    }

    private static T WithConsoleInput<T>(string input, Func<T> action)
    {
        TextReader originalInput = System.Console.In;
        TextWriter originalOutput = System.Console.Out;
        using StringReader reader = new(input);
        using StringWriter writer = new();
        System.Console.SetIn(reader);
        System.Console.SetOut(writer);
        try
        {
            return action();
        }
        finally
        {
            System.Console.SetIn(originalInput);
            System.Console.SetOut(originalOutput);
        }
    }

    private sealed class ThrowingTrackerRepository : ITrackerRepository
    {
        private readonly ArgumentException _exception;

        public ThrowingTrackerRepository(ArgumentException exception)
        {
            _exception = exception;
        }

        public void Add(Tracker tracker) => throw new NotSupportedException();

        public void Update(Tracker tracker) => throw new NotSupportedException();

        public bool Remove(Guid trackerId) => throw new NotSupportedException();

        public Tracker? GetById(Guid id) => throw _exception;

        public IReadOnlyList<Tracker> GetAll() => throw new NotSupportedException();
    }

    private sealed class NonDeletingEntryRepository : IEntryRepository
    {
        private readonly Entry _entry;

        public NonDeletingEntryRepository(Entry entry)
        {
            _entry = entry;
        }

        public void Add(Entry entry) => throw new NotSupportedException();

        public bool Remove(Guid entryId) => false;

        public void Update(Entry entry) => throw new NotSupportedException();

        public IReadOnlyList<Entry> GetByTrackerId(Guid trackerId) =>
            _entry.TrackerId == trackerId ? [_entry] : [];
    }
}
