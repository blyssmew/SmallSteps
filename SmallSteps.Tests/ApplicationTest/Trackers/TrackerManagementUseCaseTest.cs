// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the COPYING file in the project root for full license details.

namespace SmallSteps.Tests.ApplicationTest.Trackers
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Trackers;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Tests.ApplicationTest.TestDoubles;
    using Xunit;

    public class TrackerManagementUseCaseTest
    {
        private readonly InMemoryTrackerRepository _repository = new();

        private readonly Tracker _tracker;

        public TrackerManagementUseCaseTest()
        {
            _tracker = new Tracker("Daily habits");
            _repository.Add(_tracker);
        }

        [Fact]
        public void Rename_ShouldUpdateTrackerName()
        {
            RenameTrackerUseCase useCase = new(_repository);

            Tracker result = useCase.Execute(_tracker.Id, "New name");

            Assert.Equal("New name", result.Name);
            Assert.Equal("New name", _repository.GetById(_tracker.Id)!.Name);
        }

        [Fact]
        public void Rename_ShouldRejectEmptyName()
        {
            RenameTrackerUseCase useCase = new(_repository);

            Assert.Throws<ArgumentException>(
                () => useCase.Execute(_tracker.Id, " "));
        }

        [Fact]
        public void Rename_ShouldRejectUnknownTracker()
        {
            RenameTrackerUseCase useCase = new(_repository);

            Assert.Throws<KeyNotFoundException>(
                () => useCase.Execute(Guid.NewGuid(), "New name"));
        }

        [Fact]
        public void Archive_ShouldArchiveTracker()
        {
            ArchiveTrackerUseCase useCase = new(_repository);

            Tracker result = useCase.Execute(_tracker.Id);

            Assert.True(result.IsArchived);
            Assert.True(_repository.GetById(_tracker.Id)!.IsArchived);
        }

        [Fact]
        public void Archive_ShouldRejectUnknownTracker()
        {
            ArchiveTrackerUseCase useCase = new(_repository);

            Assert.Throws<KeyNotFoundException>(
                () => useCase.Execute(Guid.NewGuid()));
        }

        [Fact]
        public void Restore_ShouldRestoreArchivedTracker()
        {
            _tracker.Archive();

            RestoreTrackerUseCase useCase = new(_repository);

            Tracker result = useCase.Execute(_tracker.Id);

            Assert.False(result.IsArchived);
            Assert.False(_repository.GetById(_tracker.Id)!.IsArchived);
        }

        [Fact]
        public void Restore_ShouldRejectUnknownTracker()
        {
            RestoreTrackerUseCase useCase = new(_repository);

            Assert.Throws<KeyNotFoundException>(
                () => useCase.Execute(Guid.NewGuid()));
        }

        [Fact]
        public void Archive_ShouldKeepTrackerInRepository()
        {
            ArchiveTrackerUseCase useCase = new(_repository);

            useCase.Execute(_tracker.Id);

            Assert.Contains(_tracker, _repository.GetAll());
        }

        [Fact]
        public void Archive_ShouldRejectEmptyTrackerId()
        {
            ArchiveTrackerUseCase useCase = new(_repository);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => useCase.Execute(Guid.Empty));

            Assert.Equal("trackerId", exception.ParamName);
            Assert.Contains("cannot be empty", exception.Message);
        }

        [Fact]
        public void Rename_ShouldRejectEmptyTrackerId()
        {
            RenameTrackerUseCase useCase = new(_repository);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => useCase.Execute(Guid.Empty, "New name"));

            Assert.Equal("trackerId", exception.ParamName);
            Assert.Contains("cannot be empty", exception.Message);
        }

        [Fact]
        public void Restore_ShouldRejectEmptyTrackerId()
        {
            RestoreTrackerUseCase useCase = new(_repository);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => useCase.Execute(Guid.Empty));

            Assert.Equal("trackerId", exception.ParamName);
            Assert.Contains("cannot be empty", exception.Message);
        }
    }
}
