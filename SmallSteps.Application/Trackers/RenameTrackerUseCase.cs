// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Application.Trackers
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Abstractions;
    using SmallSteps.Domain.Trackers;

    public class RenameTrackerUseCase
    {
        private readonly ITrackerRepository _trackerRepository;

        public RenameTrackerUseCase(ITrackerRepository trackerRepository)
        {
            ArgumentNullException.ThrowIfNull(trackerRepository);
            _trackerRepository = trackerRepository;
        }

        public Tracker Execute(Guid trackerId, string newName)
        {
            if (trackerId == Guid.Empty)
            {
                throw new ArgumentException("The tracker ID cannot be empty.", nameof(trackerId));
            }

            Tracker tracker = _trackerRepository.GetById(trackerId) ?? throw new KeyNotFoundException("The tracker was not found.");

            tracker.Rename(newName);

            _trackerRepository.Update(tracker);

            return tracker;
        }
    }
}
