// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.ApplicationTest.Trackers;

using System;
using System.Collections.Generic;
using SmallSteps.Application.Trackers;
using SmallSteps.Domain.Trackers;
using SmallSteps.Tests.ApplicationTest.TestDoubles;

public sealed class DeleteTrackerUseCaseTest
{
    private readonly InMemoryTrackerRepository _repository = new();
    private readonly DeleteTrackerUseCase _useCase;

    public DeleteTrackerUseCaseTest()
    {
        _useCase = new DeleteTrackerUseCase(_repository);
    }

    [Fact]
    public void Execute_ShouldPermanentlyRemoveAnExistingTracker()
    {
        Tracker tracker = new("Daily practice");
        _repository.Add(tracker);

        _useCase.Execute(tracker.Id);

        Assert.Null(_repository.GetById(tracker.Id));
        Assert.Empty(_repository.GetAll());
    }

    [Fact]
    public void Execute_ShouldThrowWhenTrackerDoesNotExist()
    {
        Assert.Throws<KeyNotFoundException>(() => _useCase.Execute(Guid.NewGuid()));
    }

    [Fact]
    public void Execute_ShouldRejectAnEmptyTrackerId()
    {
        Assert.Throws<ArgumentException>(() => _useCase.Execute(Guid.Empty));
    }
}
