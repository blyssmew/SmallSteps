// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.ApplicationTest.Trackers
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Tests.ApplicationTest.TestDoubles;
    using Xunit;

    public sealed class UpdateTrackerDetailsUseCaseTest
    {
        private readonly InMemoryTrackerRepository _repository = new();
        private readonly Tracker _tracker;

        public UpdateTrackerDetailsUseCaseTest()
        {
            _tracker = new Tracker("Daily habits");
            _repository.Add(_tracker);
        }

        [Fact]
        public void Execute_ShouldUpdateNameIconAndDescription()
        {
            UpdateTrackerDetailsUseCase useCase = new(_repository);

            Tracker result = useCase.Execute(
                _tracker.Id,
                "Vocalisation",
                "🗣️",
                "Daily voice practice.");

            Assert.Equal("Vocalisation", result.Name);
            Assert.Equal("🗣️", result.Icon);
            Assert.Equal("Daily voice practice.", result.Description);

            Tracker persisted = _repository.GetById(_tracker.Id)!;
            Assert.Equal("Vocalisation", persisted.Name);
            Assert.Equal("🗣️", persisted.Icon);
            Assert.Equal("Daily voice practice.", persisted.Description);
        }

        [Fact]
        public void Execute_ShouldRejectUnknownTracker()
        {
            UpdateTrackerDetailsUseCase useCase = new(_repository);

            Assert.Throws<KeyNotFoundException>(() => useCase.Execute(
                Guid.NewGuid(),
                "Vocalisation",
                "🗣️",
                "Daily voice practice."));
        }

        [Fact]
        public void Execute_ShouldRejectEmptyTrackerId()
        {
            UpdateTrackerDetailsUseCase useCase = new(_repository);

            Assert.Throws<ArgumentException>(() => useCase.Execute(
                Guid.Empty,
                "Vocalisation",
                "🗣️",
                "Daily voice practice."));
        }

        [Fact]
        public void Execute_ShouldNotPersistWhenNameIsInvalid()
        {
            UpdateTrackerDetailsUseCase useCase = new(_repository);

            Assert.Throws<ArgumentException>(() => useCase.Execute(
                _tracker.Id,
                " ",
                "🗣️",
                "Daily voice practice."));

            Tracker persisted = _repository.GetById(_tracker.Id)!;
            Assert.Equal("Daily habits", persisted.Name);
            Assert.Equal("✨", persisted.Icon);
            Assert.Equal(string.Empty, persisted.Description);
        }
    }
}
