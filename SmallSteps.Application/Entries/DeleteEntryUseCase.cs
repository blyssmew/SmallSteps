// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Application.Entries
{
    using System;
    using System.Linq;
    using SmallSteps.Application.Abstractions;
    using SmallSteps.Domain.Trackers;

    public class DeleteEntryUseCase
    {
        private readonly ITrackerRepository _trackerRepository;
        private readonly IEntryRepository _entryRepository;

        public DeleteEntryUseCase(ITrackerRepository trackerRepository, IEntryRepository entryRepository)
        {
            ArgumentNullException.ThrowIfNull(trackerRepository);
            ArgumentNullException.ThrowIfNull(entryRepository);

            _trackerRepository = trackerRepository;
            _entryRepository = entryRepository;
        }

        public void Execute(Guid trackerId, Guid entryId)
        {
            if (trackerId == Guid.Empty)
            {
                throw new ArgumentException("The tracker ID cannot be empty.", nameof(trackerId));
            }

            if (entryId == Guid.Empty)
            {
                throw new ArgumentException("The entry ID cannot be empty.", nameof(entryId));
            }

            Tracker tracker = _trackerRepository.GetById(trackerId) ?? throw new KeyNotFoundException("The tracker was not found.");

            bool entryExists = _entryRepository.GetByTrackerId(tracker.Id).Any(entry => entry.Id == entryId);

            if (!entryExists)
            {
                throw new KeyNotFoundException("The entry was not found in this tracker.");
            }

            if (!_entryRepository.Remove(entryId))
            {
                throw new InvalidOperationException("The entry could not be deleted.");
            }
        }
    }
}
