// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Console.ConsoleUI
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using SmallSteps.Application.Entries;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Trackers;

    public class EntryMenu
    {
        private readonly AddEntryUseCase _addEntryUseCase;

        public EntryMenu(AddEntryUseCase addEntryUseCase)
        {
            ArgumentNullException.ThrowIfNull(addEntryUseCase);

            _addEntryUseCase = addEntryUseCase;
        }

        public void AddEntry(Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(tracker);

            Console.Clear();

            Console.WriteLine("================================");
            Console.WriteLine("           NEW ENTRY");
            Console.WriteLine("================================");
            Console.WriteLine();
            Console.WriteLine($"Tracker: {tracker.Name}");
            Console.WriteLine();

            DateTimeOffset date = ReadEntryDate();

            Dictionary<Guid, object> answers = new();

            Console.WriteLine();
            Console.WriteLine("Answer the following fields.");
            Console.WriteLine("Leave a field empty to skip it.");
            Console.WriteLine();

            foreach (FieldDefinition field in tracker.Fields.OrderBy(field => field.DisplayOrder))
            {
                if (TryReadAnswer(field, out object? answer))
                {
                    answers.Add(field.Id, answer!);
                }

                Console.WriteLine();
            }

            try
            {
                Entry entry = _addEntryUseCase.Execute(tracker.Id, date, answers);

                Console.WriteLine("Entry saved successfully!");
                Console.WriteLine($"Date: {entry.Date.ToLocalTime():g}");
                Console.WriteLine($"Answered fields: {answers.Count}/{tracker.Fields.Count}");
            }
            catch (ArgumentException exception)
            {
                Console.WriteLine($"Could not save entry: {exception.Message}");
            }
            catch (KeyNotFoundException exception)
            {
                Console.WriteLine($"Could not save entry: {exception.Message}");
            }

            Pause();
        }

        private static DateTimeOffset ReadEntryDate()
        {
            while (true)
            {
                Console.Write("Entry date (yyyy-MM-dd, Enter for today): ");

                string? input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                {
                    return DateTimeOffset.Now;
                }

                if (DateOnly.TryParseExact(
                    input,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateOnly date))
                {
                    DateTime localDateTime = date.ToDateTime(TimeOnly.MinValue);

                    TimeSpan offset = TimeZoneInfo.Local.GetUtcOffset(localDateTime);

                    return new DateTimeOffset(localDateTime, offset);
                }

                Console.WriteLine("Invalid date. Use yyyy-MM-dd.");
            }
        }

        private static bool TryReadAnswer(
            FieldDefinition field,
            out object? answer)
        {
            answer = null;

            switch (field.Type)
            {
                case FieldType.Checkbox:
                    return TryReadCheckbox(field, out answer);

                case FieldType.Duration:
                    return TryReadDuration(field, out answer);

                case FieldType.Text:
                    return TryReadText(field, out answer);

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(field),
                        "Unsupported field type.");
            }
        }

        private static bool TryReadCheckbox(
            FieldDefinition field,
            out object? answer)
        {
            answer = null;

            while (true)
            {
                Console.Write($"{field.Name} (y/n, Enter to skip): ");

                string? input = Console.ReadLine()?.Trim();

                if (string.IsNullOrEmpty(input))
                {
                    return false;
                }

                if (input.Equals("y", StringComparison.OrdinalIgnoreCase))
                {
                    answer = true;
                    return true;
                }

                if (input.Equals("n", StringComparison.OrdinalIgnoreCase))
                {
                    answer = false;
                    return true;
                }

                Console.WriteLine("Please enter y or n.");
            }
        }

        private static bool TryReadDuration(
            FieldDefinition field,
            out object? answer)
        {
            answer = null;

            while (true)
            {
                Console.Write($"{field.Name} (minutes, Enter to skip): ");

                string? input = Console.ReadLine()?.Trim();

                if (string.IsNullOrEmpty(input))
                {
                    return false;
                }

                if (int.TryParse(input, out int minutes) && minutes >= 0)
                {
                    answer = minutes;
                    return true;
                }

                Console.WriteLine("Please enter a valid non-negative number.");
            }
        }

        private static bool TryReadText(
            FieldDefinition field,
            out object? answer)
        {
            Console.Write($"{field.Name} (Enter to skip): ");

            string? input = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(input))
            {
                answer = null;
                return false;
            }

            answer = input;
            return true;
        }

        private static void Pause()
        {
            Console.WriteLine();
            Console.WriteLine("Press Enter to continue...");
            Console.ReadLine();
        }
    }
}
