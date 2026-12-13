// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console.ConsoleUI
{
    using System;
    using System.Linq;
    using System.Collections.Generic;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Trackers;

    public class TrackerMenu
    {
        private readonly CreateTrackerUseCase _createTrackerUseCase;
        private readonly GetAllTrackersUseCase _getAllTrackersUseCase;
        private readonly RenameTrackerUseCase _renameTrackerUseCase;
        private readonly ArchiveTrackerUseCase _archiveTrackerUseCase;
        private readonly RestoreTrackerUseCase _restoreTrackerUseCase;
        private readonly EntryMenu _entryMenu;
        private readonly HistoryMenu _historyMenu;

        public TrackerMenu(
            CreateTrackerUseCase createTrackerUseCase,
            GetAllTrackersUseCase getAllTrackersUseCase,
            RenameTrackerUseCase renameTrackerUseCase,
            ArchiveTrackerUseCase archiveTrackerUseCase,
            RestoreTrackerUseCase restoreTrackerUseCase,
            EntryMenu entryMenu,
            HistoryMenu historyMenu)
        {
            ArgumentNullException.ThrowIfNull(createTrackerUseCase);
            ArgumentNullException.ThrowIfNull(getAllTrackersUseCase);
            ArgumentNullException.ThrowIfNull(renameTrackerUseCase);
            ArgumentNullException.ThrowIfNull(archiveTrackerUseCase);
            ArgumentNullException.ThrowIfNull(restoreTrackerUseCase);
            ArgumentNullException.ThrowIfNull(entryMenu);
            ArgumentNullException.ThrowIfNull(historyMenu);

            _createTrackerUseCase = createTrackerUseCase;
            _getAllTrackersUseCase = getAllTrackersUseCase;
            _renameTrackerUseCase = renameTrackerUseCase;
            _archiveTrackerUseCase = archiveTrackerUseCase;
            _restoreTrackerUseCase = restoreTrackerUseCase;
            _entryMenu = entryMenu;
            _historyMenu = historyMenu;
        }

        public void Run()
        {
            bool isRunning = true;

            while (isRunning)
            {
                DisplayMenu();

                string? choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        DisplayTrackerList(false);
                        break;

                    case "2":
                        DisplayTrackerList(true);
                        break;

                    case "3":
                        CreateTracker();
                        break;

                    case "0":
                    case null:
                        isRunning = false;
                        break;

                    default:
                        Console.WriteLine("Invalid option.");
                        Pause();
                        break;
                }
            }
        }

        private static void DisplayMenu()
        {
            ClearScreen();

            Console.WriteLine("================================");
            Console.WriteLine("         MANAGE TRACKERS");
            Console.WriteLine("================================");
            Console.WriteLine();
            Console.WriteLine("1. View active trackers");
            Console.WriteLine("2. View archived trackers");
            Console.WriteLine("3. Create a tracker");
            Console.WriteLine();
            Console.WriteLine("0. Back");
            Console.WriteLine();
            Console.Write("Choose an option: ");
        }

        private void DisplayTrackerList(bool showArchived)
        {
            bool isRunning = true;

            while (isRunning)
            {
                ClearScreen();

                Console.WriteLine("================================");
                Console.WriteLine(showArchived
                    ? "        ARCHIVED TRACKERS"
                    : "         ACTIVE TRACKERS");
                Console.WriteLine("================================");
                Console.WriteLine();

                IReadOnlyList<Tracker> allTrackers = _getAllTrackersUseCase.Execute();

                List<Tracker> trackers = allTrackers
                    .Where(tracker => tracker.IsArchived == showArchived)
                    .ToList();

                if (trackers.Count == 0)
                {
                    Console.WriteLine(showArchived
                        ? "No archived trackers."
                        : "No active trackers.");

                    Pause();
                    return;
                }

                for (int i = 0; i < trackers.Count; i++)
                {
                    Tracker tracker = trackers[i];

                    Console.WriteLine($"{i + 1}. {tracker.Name}");
                    Console.WriteLine($"   Fields: {tracker.Fields.Count}");
                }

                Console.WriteLine();
                Console.WriteLine("0. Back");
                Console.WriteLine();
                Console.Write("Select a tracker: ");

                string? choice = Console.ReadLine();

                if (choice is null || choice == "0")
                {
                    isRunning = false;
                }
                else if (int.TryParse(choice, out int selectedNumber)
                    && selectedNumber >= 1
                    && selectedNumber <= trackers.Count)
                {
                    Tracker selectedTracker = trackers[selectedNumber - 1];

                    DisplayTrackerDetails(selectedTracker);
                }
                else
                {
                    Console.WriteLine("Invalid tracker selection.");
                    Pause();
                }
            }
        }

        private void DisplayTrackerDetails(Tracker tracker)
        {
            bool isRunning = true;

            while (isRunning)
            {
                ClearScreen();

                Console.WriteLine("================================");
                Console.WriteLine($"       {tracker.Name.ToUpper()}");
                Console.WriteLine("================================");
                Console.WriteLine();

                Console.WriteLine($"Name: {tracker.Name}");
                Console.WriteLine($"Status: {(tracker.IsArchived ? "Archived" : "Active")}");
                Console.WriteLine($"Fields: {tracker.Fields.Count}");

                Console.WriteLine();
                Console.WriteLine("TRACKER FIELDS");
                Console.WriteLine();

                foreach (FieldDefinition field in tracker.Fields.OrderBy(field => field.DisplayOrder))
                {
                    Console.WriteLine($"- {field.Name} ({field.Type})");
                }

                Console.WriteLine();

                if (tracker.IsArchived)
                {
                    Console.WriteLine("1. View history");
                    Console.WriteLine("2. Rename tracker");
                    Console.WriteLine("3. Restore tracker");
                }
                else
                {
                    Console.WriteLine("1. Add an entry");
                    Console.WriteLine("2. View history");
                    Console.WriteLine("3. Rename tracker");
                    Console.WriteLine("4. Archive tracker");
                }

                Console.WriteLine();
                Console.WriteLine("0. Back");
                Console.WriteLine();
                Console.Write("Choose an option: ");

                string? choice = Console.ReadLine();

                switch (choice)
                {
                    case "1" when tracker.IsArchived:
                        _historyMenu.ShowHistory(tracker);
                        break;

                    case "1":
                        _entryMenu.AddEntry(tracker);
                        break;

                    case "2" when tracker.IsArchived:
                        RenameTracker(tracker);
                        break;

                    case "2":
                        _historyMenu.ShowHistory(tracker);
                        break;

                    case "3" when tracker.IsArchived:
                        if (RestoreTracker(tracker))
                        {
                            isRunning = false;
                        }
                        break;

                    case "3":
                        RenameTracker(tracker);
                        break;

                    case "4" when !tracker.IsArchived:
                        if (ArchiveTracker(tracker))
                        {
                            isRunning = false;
                        }
                        break;

                    case "0":
                    case null:
                        isRunning = false;
                        break;

                    default:
                        Console.WriteLine("Invalid option.");
                        Pause();
                        break;
                }
            }
        }

        private void CreateTracker()
        {
            ClearScreen();

            Console.WriteLine("================================");
            Console.WriteLine("          NEW TRACKER");
            Console.WriteLine("================================");
            Console.WriteLine();

            Console.Write("Tracker name: ");

            string? trackerName = Console.ReadLine();

            if (trackerName is null)
                return;

            List<FieldDefinition> fields = [];

            Console.WriteLine();
            Console.WriteLine("Add fields to your tracker.");
            Console.WriteLine("Leave the field name empty when finished.");
            Console.WriteLine();

            while (true)
            {
                Console.Write($"Field {fields.Count + 1} name: ");

                string? fieldName = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(fieldName))
                    break;

                if (!TryReadFieldType(out FieldType fieldType))
                {
                    Console.WriteLine("Tracker creation cancelled.");
                    Pause();
                    return;
                }

                try
                {
                    FieldDefinition field = new(fieldName, fieldType, fields.Count);

                    fields.Add(field);

                    Console.WriteLine($"Added: {field.Name} ({field.Type})");
                    Console.WriteLine();
                }
                catch (ArgumentException exception)
                {
                    Console.WriteLine($"Invalid field: {exception.Message}");
                    Console.WriteLine();
                }
            }

            if (fields.Count == 0)
            {
                Console.WriteLine("A tracker must have at least one field.");
                Pause();
                return;
            }

            try
            {
                Tracker tracker = _createTrackerUseCase.Execute(
                    trackerName,
                    fields);

                Console.WriteLine();
                Console.WriteLine($"Tracker '{tracker.Name}' created successfully!");
                Console.WriteLine($"Fields: {tracker.Fields.Count}");
            }
            catch (ArgumentException exception)
            {
                Console.WriteLine();
                Console.WriteLine($"Could not create tracker: {exception.Message}");
            }

            Pause();
        }

        private void RenameTracker(Tracker tracker)
        {
            Console.WriteLine();
            Console.WriteLine($"Current name: {tracker.Name}");
            Console.Write("New tracker name: ");

            string? newName = Console.ReadLine();

            try
            {
                Tracker renamedTracker = _renameTrackerUseCase.Execute(
                    tracker.Id,
                    newName ?? string.Empty);

                Console.WriteLine();
                Console.WriteLine($"Tracker renamed to '{renamedTracker.Name}'.");
            }
            catch (ArgumentException exception)
            {
                Console.WriteLine($"Could not rename tracker: {exception.Message}");
            }
            catch (KeyNotFoundException exception)
            {
                Console.WriteLine($"Could not rename tracker: {exception.Message}");
            }

            Pause();
        }

        private bool ArchiveTracker(Tracker tracker)
        {
            Console.WriteLine();
            Console.WriteLine($"Archive '{tracker.Name}'?");
            Console.Write("Confirm (y/n): ");

            string? choice = Console.ReadLine()?.Trim();

            if (!string.Equals(choice, "y", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Archiving cancelled.");
                Pause();
                return false;
            }

            try
            {
                _archiveTrackerUseCase.Execute(tracker.Id);

                Console.WriteLine();
                Console.WriteLine("Tracker archived successfully.");

                Pause();
                return true;
            }
            catch (KeyNotFoundException exception)
            {
                Console.WriteLine($"Could not archive tracker: {exception.Message}");
                Pause();
                return false;
            }
        }

        private bool RestoreTracker(Tracker tracker)
        {
            Console.WriteLine();
            Console.WriteLine($"Restore '{tracker.Name}'?");
            Console.Write("Confirm (y/n): ");

            string? choice = Console.ReadLine()?.Trim();

            if (!string.Equals(choice, "y", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Restoration cancelled.");
                Pause();
                return false;
            }

            try
            {
                _restoreTrackerUseCase.Execute(tracker.Id);

                Console.WriteLine();
                Console.WriteLine("Tracker restored successfully.");

                Pause();
                return true;
            }
            catch (KeyNotFoundException exception)
            {
                Console.WriteLine($"Could not restore tracker: {exception.Message}");
                Pause();
                return false;
            }
        }

        private static bool TryReadFieldType(out FieldType fieldType)
        {
            fieldType = default;

            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("Field type:");
                Console.WriteLine("1. Checkbox");
                Console.WriteLine("2. Duration");
                Console.WriteLine("3. Text");
                Console.WriteLine("0. Cancel tracker creation");
                Console.WriteLine();
                Console.Write("Choose a type: ");

                string? choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        fieldType = FieldType.Checkbox;
                        return true;

                    case "2":
                        fieldType = FieldType.Duration;
                        return true;

                    case "3":
                        fieldType = FieldType.Text;
                        return true;

                    case "0":
                    case null:
                        return false;

                    default:
                        Console.WriteLine("Invalid option.");
                        break;
                }
            }
        }

        private static void Pause()
        {
            Console.WriteLine();
            Console.WriteLine("Press Enter to continue...");
            Console.ReadLine();
        }

        public static void ClearScreen()
        {
            Console.Clear();
            Console.Write("\u001b[H\u001b[2J\u001b[3J");
            Console.SetCursorPosition(0, 0);
        }
    }
}
