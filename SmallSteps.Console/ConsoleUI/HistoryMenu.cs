// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console.ConsoleUI
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SmallSteps.Application.Entries;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Trackers;

    public class HistoryMenu
    {
        private readonly GetTrackerHistoryUseCase _getTrackerHistoryUseCase;
        private readonly EntryDetailMenu _entryDetailMenu;

        public HistoryMenu(GetTrackerHistoryUseCase getTrackerHistoryUseCase, EntryDetailMenu entryDetailMenu)
        {
            ArgumentNullException.ThrowIfNull(getTrackerHistoryUseCase);
            ArgumentNullException.ThrowIfNull(entryDetailMenu);

            _getTrackerHistoryUseCase = getTrackerHistoryUseCase;
            _entryDetailMenu = entryDetailMenu;
        }

        public void ShowHistory(Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(tracker);

            bool isRunning = true;

            while (isRunning)
            {
                ClearScreen();

                Console.WriteLine("================================");
                Console.WriteLine("          ENTRY HISTORY");
                Console.WriteLine("================================");
                Console.WriteLine();
                Console.WriteLine($"Tracker: {tracker.Name}");
                Console.WriteLine();

                IReadOnlyList<Entry> history = _getTrackerHistoryUseCase.Execute(tracker.Id);

                if (history.Count == 0)
                {
                    Console.WriteLine("No entries recorded yet.");
                    Pause();
                    return;
                }

                for (int i = 0; i < history.Count; i++)
                {
                    Entry entry = history[i];

                    int answeredFields = entry.Responses.Count(response => response.HasValue);

                    Console.WriteLine($"{i + 1}. {entry.Date.ToLocalTime():g} | " + $"{answeredFields}/{tracker.Fields.Count} answered");
                }

                Console.WriteLine();
                Console.WriteLine("0. Back");
                Console.WriteLine();
                Console.Write("Select an entry: ");

                string? choice = Console.ReadLine();

                if (choice is null || choice == "0")
                {
                    isRunning = false;
                }
                else if (int.TryParse(choice, out int selectedNumber) && selectedNumber >= 1 && selectedNumber <= history.Count)
                {
                    Entry selectedEntry = history[selectedNumber - 1];

                    _entryDetailMenu.ShowDetails(selectedEntry, tracker);
                }
                else
                {
                    Console.WriteLine("Invalid entry selection.");
                    Pause();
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
