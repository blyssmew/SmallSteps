// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Application.Trackers
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Abstractions;
    using SmallSteps.Domain.Trackers;

    /// <summary>
    /// Updates the user-facing details of an existing tracker.
    /// </summary>
    public sealed class UpdateTrackerDetailsUseCase
    {
        private readonly ITrackerRepository _trackerRepository;

        public UpdateTrackerDetailsUseCase(ITrackerRepository trackerRepository)
        {
            ArgumentNullException.ThrowIfNull(trackerRepository);
            _trackerRepository = trackerRepository;
        }

        public Tracker Execute(Guid trackerId, string name, string icon, string description)
        {
            if (trackerId == Guid.Empty)
            {
                throw new ArgumentException("The tracker ID cannot be empty.", nameof(trackerId));
            }

            Tracker tracker = _trackerRepository.GetById(trackerId)
                ?? throw new KeyNotFoundException("The tracker was not found.");

            tracker.UpdateDetails(name, icon, description);
            _trackerRepository.Update(tracker);

            return tracker;
        }
    }
}
