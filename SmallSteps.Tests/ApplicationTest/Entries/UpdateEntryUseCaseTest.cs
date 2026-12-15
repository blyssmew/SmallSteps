namespace SmallSteps.Tests.ApplicationTest.Entries
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Application.Entries;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Tests.ApplicationTest.TestDoubles;
    using Xunit;

    public class UpdateEntryUseCaseTest
    {
        private readonly InMemoryTrackerRepository _trackerRepository = new();
        private readonly InMemoryEntryRepository _entryRepository = new();

        private readonly Tracker _tracker;
        private readonly FieldDefinition _checkboxField;
        private readonly FieldDefinition _durationField;
        private readonly FieldDefinition _textField;

        private readonly Entry _entry;
        private readonly UpdateEntryUseCase _useCase;

        public UpdateEntryUseCaseTest()
        {
            _tracker = new Tracker("Daily habits");

            _checkboxField = new("Exercise", FieldType.Checkbox, 0);
            _durationField = new("Duration", FieldType.Duration, 1);
            _textField = new("Notes", FieldType.Text, 2);

            _tracker.AddField(_checkboxField);
            _tracker.AddField(_durationField);
            _tracker.AddField(_textField);

            _trackerRepository.Add(_tracker);

            AddEntryUseCase addEntry = new(_trackerRepository, _entryRepository);

            _entry = addEntry.Execute(
                _tracker.Id,
                DateTimeOffset.UtcNow,
                new Dictionary<Guid, object>
                {
                    [_checkboxField.Id] = true,
                    [_durationField.Id] = 30,
                    [_textField.Id] = "Original notes."
                });

            _useCase = new UpdateEntryUseCase(_trackerRepository, _entryRepository);
        }

        [Fact]
        public void Execute_ShouldUpdateDateAndProvidedAnswers()
        {
            DateTimeOffset newDate = DateTimeOffset.UtcNow.AddDays(1);

            Dictionary<Guid, object?> answers = new()
            {
                [_checkboxField.Id] = false,
                [_textField.Id] = "Updated notes."
            };

            Entry updated = _useCase.Execute(_tracker.Id, _entry.Id, newDate, answers);

            Assert.Equal(newDate.ToUniversalTime(), updated.Date);

            Assert.True(GetResponse(_checkboxField.Id).TryGetValue(out object? checkbox));
            Assert.Equal(false, checkbox);

            // The omitted duration answer must remain unchanged.
            Assert.True(GetResponse(_durationField.Id).TryGetValue(out object? duration));
            Assert.Equal(30, duration);

            Assert.True(GetResponse(_textField.Id).TryGetValue(out object? notes));
            Assert.Equal("Updated notes.", notes);

            Assert.Equal(1, _entryRepository.UpdateCount);
        }

        [Fact]
        public void Execute_ShouldClearAnswer_WhenNullIsProvided()
        {
            Dictionary<Guid, object?> answers = new()
            {
                [_durationField.Id] = null
            };

            _useCase.Execute(_tracker.Id, _entry.Id, _entry.Date, answers);

            Assert.False(GetResponse(_durationField.Id).HasValue);
        }

        [Fact]
        public void Execute_ShouldNotModifyEntry_WhenValueIsInvalid()
        {
            DateTimeOffset originalDate = _entry.Date;

            Dictionary<Guid, object?> answers = new()
            {
                [_checkboxField.Id] = false,
                [_durationField.Id] = "Invalid duration"
            };

            Assert.Throws<ArgumentException>(() => _useCase.Execute(_tracker.Id, _entry.Id, DateTimeOffset.UtcNow.AddDays(1), answers));

            Assert.Equal(originalDate, _entry.Date);

            Assert.True(GetResponse(_checkboxField.Id).TryGetValue(out object? value));
            Assert.Equal(true, value);

            Assert.Equal(0, _entryRepository.UpdateCount);
        }

        [Fact]
        public void Execute_ShouldRejectUnknownField()
        {
            Dictionary<Guid, object?> answers = new()
            {
                [Guid.NewGuid()] = "Invalid field"
            };

            Assert.Throws<ArgumentException>(() => _useCase.Execute(_tracker.Id, _entry.Id, _entry.Date, answers));
        }

        [Fact]
        public void Execute_ShouldRejectUnknownEntry()
        {
            Assert.Throws<KeyNotFoundException>(() => _useCase.Execute(_tracker.Id, Guid.NewGuid(), _entry.Date, new Dictionary<Guid, object?>()));
        }

        [Fact]
        public void Execute_ShouldRejectUnknownTracker()
        {
            Assert.Throws<KeyNotFoundException>(() => _useCase.Execute(Guid.NewGuid(), _entry.Id, _entry.Date, new Dictionary<Guid, object?>()));
        }

        private Response GetResponse(Guid fieldId)
        {
            return Assert.Single(_entry.Responses, response => response.FieldDefinitionId == fieldId);
        }

        [Fact]
        public void Constructor_ShouldThrowArgumentNullException_WhenTrackerRepositoryIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new UpdateEntryUseCase(null!, _entryRepository));
        }

        [Fact]
        public void Constructor_ShouldThrowArgumentNullException_WhenEntryRepositoryIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new UpdateEntryUseCase(_trackerRepository, null!));
        }

        [Fact]
        public void Execute_ShouldThrowArgumentNullException_WhenAnswersIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => _useCase.Execute(_tracker.Id, _entry.Id, _entry.Date, null!));
        }

        [Fact]
        public void Execute_ShouldThrowArgumentException_WhenTrackerIdIsEmpty()
        {
            Assert.Throws<ArgumentException>(() => _useCase.Execute(Guid.Empty, _entry.Id, _entry.Date, new Dictionary<Guid, object?>()));
        }

        [Fact]
        public void Execute_ShouldThrowArgumentException_WhenEntryIdIsEmpty()
        {
            Assert.Throws<ArgumentException>(() => _useCase.Execute(_tracker.Id, Guid.Empty, _entry.Date, new Dictionary<Guid, object?>()));
        }

        [Fact]
        public void Execute_ShouldThrowInvalidOperationException_WhenEntryIsMissingResponseForTrackerField()
        {
            // Add a new field to the tracker after the entry was already created
            FieldDefinition newField = new("Mood", FieldType.Text, 3);
            _tracker.AddField(newField);

            Dictionary<Guid, object?> answers = new()
            {
                [newField.Id] = "Good"
            };

            Assert.Throws<InvalidOperationException>(() => _useCase.Execute(_tracker.Id, _entry.Id, _entry.Date, answers));
        }

    }
}
