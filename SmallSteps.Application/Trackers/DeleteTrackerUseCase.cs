// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Application.Trackers
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Abstractions;

    /// <summary>
    /// Permanently deletes a tracker and all data owned by it.
    /// </summary>
    public sealed class DeleteTrackerUseCase
    {
        private readonly ITrackerRepository _trackerRepository;

        public DeleteTrackerUseCase(ITrackerRepository trackerRepository)
        {
            ArgumentNullException.ThrowIfNull(trackerRepository);
            _trackerRepository = trackerRepository;
        }

        public void Execute(Guid trackerId)
        {
            if (trackerId == Guid.Empty)
            {
                throw new ArgumentException("The tracker ID cannot be empty.", nameof(trackerId));
            }

            if (!_trackerRepository.Remove(trackerId))
            {
                throw new KeyNotFoundException("The tracker was not found.");
            }
        }
    }
}
