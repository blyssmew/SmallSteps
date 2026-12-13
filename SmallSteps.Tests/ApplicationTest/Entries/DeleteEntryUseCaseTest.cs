namespace SmallSteps.Tests.ApplicationTest.Entries
{
    using System;
    using SmallSteps.Application.Entries;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Tests.ApplicationTest.TestDoubles;
    using Xunit;

    public class DeleteEntryUseCaseTest
    {
        private readonly InMemoryTrackerRepository _trackerRepository = new();
        private readonly InMemoryEntryRepository _entryRepository = new();

        private readonly Tracker _tracker;
        private readonly Entry _entry;

        private readonly DeleteEntryUseCase _useCase;

        public DeleteEntryUseCaseTest()
        {
            _tracker = new Tracker("Daily habits");
            _trackerRepository.Add(_tracker);

            _entry = new Entry(_tracker.Id, DateTimeOffset.UtcNow);
            _entryRepository.Add(_entry);

            _useCase = new DeleteEntryUseCase(_trackerRepository, _entryRepository);
        }

        [Fact]
        public void Execute_ShouldDeleteEntry()
        {
            _useCase.Execute(_tracker.Id, _entry.Id);

            Assert.Empty(_entryRepository.GetByTrackerId(_tracker.Id));
        }

        [Fact]
        public void Execute_ShouldOnlyDeleteSpecifiedEntry()
        {
            Entry anotherEntry = new(_tracker.Id, DateTimeOffset.UtcNow);
            _entryRepository.Add(anotherEntry);

            _useCase.Execute(_tracker.Id, _entry.Id);

            Assert.Single(_entryRepository.GetByTrackerId(_tracker.Id));
            Assert.Contains(anotherEntry, _entryRepository.GetByTrackerId(_tracker.Id));
        }

        [Fact]
        public void Execute_ShouldRejectUnknownTracker()
        {
            Assert.Throws<KeyNotFoundException>(() => _useCase.Execute(Guid.NewGuid(), _entry.Id));

            Assert.Single(_entryRepository.GetByTrackerId(_tracker.Id));
        }

        [Fact]
        public void Execute_ShouldRejectUnknownEntry()
        {
            Assert.Throws<KeyNotFoundException>(() => _useCase.Execute(_tracker.Id, Guid.NewGuid()));

            Assert.Single(_entryRepository.GetByTrackerId(_tracker.Id));
        }

        [Fact]
        public void Execute_ShouldRejectEmptyTrackerId()
        {
            Assert.Throws<ArgumentException>(() => _useCase.Execute(Guid.Empty, _entry.Id));
        }

        [Fact]
        public void Execute_ShouldRejectEmptyEntryId()
        {
            Assert.Throws<ArgumentException>(() => _useCase.Execute(_tracker.Id, Guid.Empty));
        }
    }
}
