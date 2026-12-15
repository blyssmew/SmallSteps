// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Application.Entries
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SmallSteps.Application.Abstractions;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;

    public class UpdateEntryUseCase
    {
        private readonly ITrackerRepository _trackerRepository;
        private readonly IEntryRepository _entryRepository;

        public UpdateEntryUseCase(ITrackerRepository trackerRepository, IEntryRepository entryRepository)
        {
            ArgumentNullException.ThrowIfNull(trackerRepository);
            ArgumentNullException.ThrowIfNull(entryRepository);

            _trackerRepository = trackerRepository;
            _entryRepository = entryRepository;
        }

        public Entry Execute(Guid trackerId, Guid entryId, DateTimeOffset date, IReadOnlyDictionary<Guid, object?> answers)
        {
            ArgumentNullException.ThrowIfNull(answers);

            if (trackerId == Guid.Empty)
            {
                throw new ArgumentException("The tracker ID cannot be empty.", nameof(trackerId));
            }

            if (entryId == Guid.Empty)
            {
                throw new ArgumentException("The entry ID cannot be empty.", nameof(entryId));
            }

            Tracker tracker = _trackerRepository.GetById(trackerId) ?? throw new KeyNotFoundException("The tracker was not found.");

            Entry entry = _entryRepository.GetByTrackerId(tracker.Id).FirstOrDefault(existing => existing.Id == entryId) ?? throw new KeyNotFoundException("The entry was not found in this tracker.");

            // Validate all supplied answers before modifying the entry.
            foreach (KeyValuePair<Guid, object?> answer in answers)
            {
                FieldDefinition? field = tracker.Fields.FirstOrDefault(existing => existing.Id == answer.Key);

                if (field is null)
                {
                    throw new ArgumentException("An answer was provided for a field that does not belong to this tracker.", nameof(answers));
                }

                Response? existingResponse = entry.Responses.FirstOrDefault(response => response.FieldDefinitionId == field.Id);

                if (existingResponse is null)
                {
                    throw new InvalidOperationException("The entry is missing a response for one of the tracker's fields.");
                }

                // Use the Domain validation without changing the existing response.
                if (answer.Value is not null)
                {
                    Response validationResponse = new(entry, tracker, field);
                    validationResponse.SetValue(answer.Value);
                }
            }

            // Apply changes after validation succeeds.
            entry.ChangeDate(date);

            foreach (KeyValuePair<Guid, object?> answer in answers)
            {
                Response response = entry.Responses.First(existing => existing.FieldDefinitionId == answer.Key);

                if (answer.Value is null)
                {
                    response.Clear();
                }
                else
                {
                    response.SetValue(answer.Value);
                }
            }

            _entryRepository.Update(entry);

            return entry;
        }
    }
}
