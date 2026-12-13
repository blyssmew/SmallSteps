// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console.ConsoleUI
{
    using System;
    using System.Linq;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;

    public class EntryDetailMenu
    {
        public void ShowDetails(Entry entry, Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentNullException.ThrowIfNull(tracker);

            Console.Clear();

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

            Console.WriteLine("--------------------------------");
            Console.WriteLine("Press Enter to return...");

            Console.ReadLine();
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
    }
}
