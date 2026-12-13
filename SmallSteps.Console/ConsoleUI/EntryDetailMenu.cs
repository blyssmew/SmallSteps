// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console.ConsoleUI
{
    using System;
    using System.Linq;
    using SmallSteps.Application.Entries;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;

    public class EntryDetailMenu
    {
        private readonly EntryMenu _entryMenu;
        private readonly DeleteEntryUseCase _deleteEntryUseCase;

        public EntryDetailMenu(
            EntryMenu entryMenu,
            DeleteEntryUseCase deleteEntryUseCase)
        {
            ArgumentNullException.ThrowIfNull(entryMenu);
            ArgumentNullException.ThrowIfNull(deleteEntryUseCase);

            _entryMenu = entryMenu;
            _deleteEntryUseCase = deleteEntryUseCase;
        }

        public void ShowDetails(Entry entry, Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentNullException.ThrowIfNull(tracker);

            bool isRunning = true;

            while (isRunning)
            {
                DisplayEntry(entry, tracker);

                Console.WriteLine();
                Console.WriteLine("1. Edit entry");
                Console.WriteLine("2. Delete entry");
                Console.WriteLine();
                Console.WriteLine("0. Back");
                Console.WriteLine();
                Console.Write("Choose an option: ");

                string? choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        _entryMenu.EditEntry(entry, tracker);
                        break;

                    case "2":
                        if (DeleteEntry(entry, tracker))
                        {
                            return;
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

        private static void DisplayEntry(Entry entry, Tracker tracker)
        {
            ClearScreen();

            Console.WriteLine("================================");
            Console.WriteLine("          ENTRY DETAILS");
            Console.WriteLine("================================");
            Console.WriteLine();

            Console.WriteLine($"Tracker: {tracker.Name}");
            Console.WriteLine();
            Console.WriteLine(entry.Date.ToLocalTime().ToString("f"));
            Console.WriteLine();

            foreach (FieldDefinition field in tracker.Fields.OrderBy(field => field.DisplayOrder))
            {
                Console.WriteLine(field.Name);
                Console.WriteLine(GetResponseValue(entry, field));
                Console.WriteLine();
            }
        }

        private static string GetResponseValue(Entry entry, FieldDefinition field)
        {
            Response? response = entry.Responses.FirstOrDefault(response => response.FieldDefinitionId == field.Id);

            if (response is null || !response.TryGetValue(out object? value))
            {
                return "Not answered";
            }

            return value switch
            {
                bool checkbox => checkbox ? "Yes" : "No",
                int duration => $"{duration} minutes",
                string text => text,
                _ => value?.ToString() ?? "Unknown"
            };
        }

        private bool DeleteEntry(Entry entry, Tracker tracker)
        {
            Console.WriteLine();
            Console.WriteLine($"Are you sure you want to delete this entry from {tracker.Name}?");
            Console.Write("Confirm deletion (y/n): ");

            string? choice = Console.ReadLine()?.Trim();

            if (!string.Equals(choice, "y", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Deletion cancelled.");
                Pause();
                return false;
            }

            try
            {
                _deleteEntryUseCase.Execute(tracker.Id, entry.Id);

                Console.WriteLine();
                Console.WriteLine("Entry deleted successfully!");

                Pause();
                return true;
            }
            catch (KeyNotFoundException exception)
            {
                Console.WriteLine($"Could not delete entry: {exception.Message}");
                Pause();
                return false;
            }
            catch (InvalidOperationException exception)
            {
                Console.WriteLine($"Could not delete entry: {exception.Message}");
                Pause();
                return false;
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
