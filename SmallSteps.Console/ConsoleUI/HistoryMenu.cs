// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console.ConsoleUI
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SmallSteps.Application.Entries;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;

    public class HistoryMenu
    {
        private readonly GetTrackerHistoryUseCase _getTrackerHistoryUseCase;

        public HistoryMenu(GetTrackerHistoryUseCase getTrackerHistoryUseCase)
        {
            ArgumentNullException.ThrowIfNull(getTrackerHistoryUseCase);

            _getTrackerHistoryUseCase = getTrackerHistoryUseCase;
        }

        public void ShowHistory(Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(tracker);

            Console.Clear();

            Console.WriteLine("================================");
            Console.WriteLine("          ENTRY HISTORY");
            Console.WriteLine("================================");
            Console.WriteLine();
            Console.WriteLine($"Tracker: {tracker.Name}");
            Console.WriteLine();

            IReadOnlyList<Entry> history =
                _getTrackerHistoryUseCase.Execute(tracker.Id);

            if (history.Count == 0)
            {
                Console.WriteLine("No entries recorded yet.");
            }
            else
            {
                foreach (Entry entry in history)
                {
                    DisplayEntry(entry, tracker);
                }
            }

            Pause();
        }

        private static void DisplayEntry(Entry entry, Tracker tracker)
        {
            Console.WriteLine("--------------------------------");
            Console.WriteLine($"{entry.Date.ToLocalTime():D}");
            Console.WriteLine("--------------------------------");

            foreach (FieldDefinition field in tracker.Fields.OrderBy(field => field.DisplayOrder))
            {
                string value = GetResponseValue(entry, field);

                Console.WriteLine($"{field.Name}: {value}");
            }

            int answeredFields = entry.Responses.Count(response => response.HasValue);

            Console.WriteLine();
            Console.WriteLine($"Answered fields: {answeredFields}/{tracker.Fields.Count}");
            Console.WriteLine();
        }

        private static string GetResponseValue(Entry entry, FieldDefinition field)
        {
            Response? response = entry.Responses.FirstOrDefault(
                response => response.FieldDefinitionId == field.Id);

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

        private static void Pause()
        {
            Console.WriteLine();
            Console.WriteLine("Press Enter to continue...");
            Console.ReadLine();
        }
    }
}
