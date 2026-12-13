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
        private readonly UpdateEntryUseCase _updateEntryUseCase;

        public EntryMenu(AddEntryUseCase addEntryUseCase, UpdateEntryUseCase updateEntryUseCase)
        {
            ArgumentNullException.ThrowIfNull(addEntryUseCase);
            ArgumentNullException.ThrowIfNull(updateEntryUseCase);

            _addEntryUseCase = addEntryUseCase;
            _updateEntryUseCase = updateEntryUseCase;
        }

        public void AddEntry(Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(tracker);

            ClearScreen();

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

        public void EditEntry(Entry entry, Tracker tracker)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentNullException.ThrowIfNull(tracker);

            ClearScreen();

            Console.WriteLine("================================");
            Console.WriteLine("           EDIT ENTRY");
            Console.WriteLine("================================");
            Console.WriteLine();
            Console.WriteLine($"Tracker: {tracker.Name}");
            Console.WriteLine();

            DateTimeOffset date = ReadUpdatedEntryDate(entry.Date);

            Dictionary<Guid, object?> answers = new();

            Console.WriteLine();
            Console.WriteLine("Update your field responses.");
            Console.WriteLine();

            foreach (FieldDefinition field in tracker.Fields.OrderBy(field => field.DisplayOrder))
            {
                int choice = ReadEditChoice(field);

                switch (choice)
                {
                    case 1:
                        if (TryReadAnswer(field, out object? answer))
                        {
                            answers[field.Id] = answer;
                        }
                        else
                        {
                            Console.WriteLine("Keeping existing answer.");
                        }

                        break;

                    case 2:
                        answers[field.Id] = null;
                        Console.WriteLine("Answer will be cleared.");
                        break;

                    case 0:
                        Console.WriteLine("Keeping existing answer.");
                        break;
                }

                Console.WriteLine();
            }

            try
            {
                Entry updatedEntry = _updateEntryUseCase.Execute(tracker.Id, entry.Id, date, answers);

                Console.WriteLine("Entry updated successfully!");
                Console.WriteLine($"Date: {updatedEntry.Date.ToLocalTime():g}");
            }
            catch (ArgumentException exception)
            {
                Console.WriteLine($"Could not update entry: {exception.Message}");
            }
            catch (KeyNotFoundException exception)
            {
                Console.WriteLine($"Could not update entry: {exception.Message}");
            }
            catch (InvalidOperationException exception)
            {
                Console.WriteLine($"Could not update entry: {exception.Message}");
            }

            Pause();
        }

        private static int ReadEditChoice(FieldDefinition field)
        {
            while (true)
            {
                Console.WriteLine($"Update \"{field.Name}\"?");
                Console.WriteLine("1. Change answer");
                Console.WriteLine("2. Clear answer");
                Console.WriteLine("0. Keep current answer");
                Console.WriteLine();
                Console.Write("Choose an option: ");

                string? choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        return 1;

                    case "2":
                        return 2;

                    case "0":
                    case null:
                        return 0;

                    default:
                        Console.WriteLine("Invalid option.");
                        Console.WriteLine();
                        break;
                }
            }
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

                if (DateOnly.TryParseExact(input, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                {
                    DateTime localDateTime = date.ToDateTime(TimeOnly.MinValue);
                    TimeSpan offset = TimeZoneInfo.Local.GetUtcOffset(localDateTime);

                    return new DateTimeOffset(localDateTime, offset);
                }

                Console.WriteLine("Invalid date. Use yyyy-MM-dd.");
            }
        }

        private static DateTimeOffset ReadUpdatedEntryDate(DateTimeOffset currentDate)
        {
            while (true)
            {
                Console.WriteLine($"Current date: {currentDate.ToLocalTime():d}");
                Console.Write("New date (yyyy-MM-dd, Enter to keep current): ");

                string? input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                {
                    return currentDate;
                }

                if (DateOnly.TryParseExact(input, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                {
                    DateTime localDateTime = date.ToDateTime(TimeOnly.MinValue);
                    TimeSpan offset = TimeZoneInfo.Local.GetUtcOffset(localDateTime);

                    return new DateTimeOffset(localDateTime, offset);
                }

                Console.WriteLine("Invalid date. Use yyyy-MM-dd.");
            }
        }

        private static bool TryReadAnswer(FieldDefinition field, out object? answer)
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
                    throw new ArgumentOutOfRangeException(nameof(field), "Unsupported field type.");
            }
        }

        private static bool TryReadCheckbox(FieldDefinition field, out object? answer)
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

        private static bool TryReadDuration(FieldDefinition field, out object? answer)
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

        public static void ClearScreen()
        {
            Console.Clear();
            Console.Write("\u001b[H\u001b[2J\u001b[3J");
            Console.SetCursorPosition(0, 0);
        }
    }
}
