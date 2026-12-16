// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.InfrastructureTest
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using Microsoft.Data.Sqlite;
    using SmallSteps.Domain.Entries;
    using SmallSteps.Domain.Fields;
    using SmallSteps.Domain.Responses;
    using SmallSteps.Domain.Trackers;
    using SmallSteps.Infrastructure.Persistence;

    public sealed class SqliteEntryRepositoryTest : IDisposable
    {
        private readonly string _directoryPath;
        private readonly SqliteConnectionFactory _connectionFactory;
        private readonly SqliteTrackerRepository _trackerRepository;
        private readonly SqliteEntryRepository _repository;

        public SqliteEntryRepositoryTest()
        {
            _directoryPath = Path.Combine(
                Path.GetTempPath(),
                "SmallSteps.Tests",
                Guid.NewGuid().ToString("N"));

            string databasePath = Path.Combine(_directoryPath, "smallsteps.db");
            _connectionFactory = new SqliteConnectionFactory(databasePath);

            SmallStepsDatabase database = new(_connectionFactory);
            database.Initialize();

            _trackerRepository = new SqliteTrackerRepository(_connectionFactory);
            _repository = new SqliteEntryRepository(_connectionFactory);
        }

        [Fact]
        public void Add_ShouldPersistEntryAndAllTypedResponses()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            FieldDefinition checkboxField = new("Completed", FieldType.Checkbox, 0);
            FieldDefinition durationField = new("Duration", FieldType.Duration, 1);
            FieldDefinition textField = new("Notes", FieldType.Text, 2);
            FieldDefinition unansweredField = new("Mood", FieldType.Checkbox, 3);

            tracker.AddField(checkboxField);
            tracker.AddField(durationField);
            tracker.AddField(textField);
            tracker.AddField(unansweredField);
            _trackerRepository.Add(tracker);

            DateTimeOffset originalDate = new(
                2026, 12, 12, 13, 45, 0, TimeSpan.FromHours(-5));

            Entry entry = new(tracker.Id, originalDate);

            Response checkbox = new(entry, tracker, checkboxField);
            checkbox.SetValue(false);

            Response duration = new(entry, tracker, durationField);
            duration.SetValue(0);

            Response text = new(entry, tracker, textField);
            text.SetValue(string.Empty);

            Response unanswered = new(entry, tracker, unansweredField);

            entry.AddResponse(checkbox);
            entry.AddResponse(duration);
            entry.AddResponse(text);
            entry.AddResponse(unanswered);

            // Act
            _repository.Add(entry);
            Entry result = Assert.Single(_repository.GetByTrackerId(tracker.Id));

            // Assert: entry identity and UTC date.
            Assert.Equal(entry.Id, result.Id);
            Assert.Equal(tracker.Id, result.TrackerId);
            Assert.Equal(originalDate.ToUniversalTime(), result.Date);

            // Assert: response identities and values are preserved.
            Assert.Equal(4, result.Responses.Count);

            Response restoredCheckbox = Assert.Single(result.Responses, response => response.FieldDefinitionId == checkboxField.Id);
            Assert.Equal(checkbox.Id, restoredCheckbox.Id);
            Assert.True(restoredCheckbox.TryGetValue(out object? checkboxValue));
            Assert.Equal(false, checkboxValue);

            Response restoredDuration = Assert.Single(result.Responses, response => response.FieldDefinitionId == durationField.Id);
            Assert.Equal(duration.Id, restoredDuration.Id);
            Assert.True(restoredDuration.TryGetValue(out object? durationValue));
            Assert.Equal(0, durationValue);

            Response restoredText = Assert.Single(result.Responses, response => response.FieldDefinitionId == textField.Id);
            Assert.Equal(text.Id, restoredText.Id);
            Assert.True(restoredText.TryGetValue(out object? textValue));
            Assert.Equal(string.Empty, textValue);

            Response restoredUnanswered = Assert.Single(result.Responses, response => response.FieldDefinitionId == unansweredField.Id);
            Assert.Equal(unanswered.Id, restoredUnanswered.Id);
            Assert.False(restoredUnanswered.HasValue);
            Assert.False(restoredUnanswered.TryGetValue(out _));
        }

        [Fact]
        public void Add_ShouldSupportEntryWithoutResponses()
        {
            // Arrange
            Tracker tracker = new("Tracker without fields");
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);

            // Act
            _repository.Add(entry);

            // Assert
            Entry result = Assert.Single(_repository.GetByTrackerId(tracker.Id));
            Assert.Equal(entry.Id, result.Id);
            Assert.Empty(result.Responses);
        }

        [Fact]
        public void Add_ShouldRollbackEntryWhenResponseViolatesTrackerRelationship()
        {
            // Arrange
            Tracker ownerTracker = new("Owner tracker");
            _trackerRepository.Add(ownerTracker);

            Tracker otherTracker = new("Other tracker");
            FieldDefinition otherField = new("Other field", FieldType.Text, 0);
            otherTracker.AddField(otherField);
            _trackerRepository.Add(otherTracker);

            Entry entry = new(ownerTracker.Id, DateTimeOffset.UtcNow);

            // Create a response whose EntryId matches but whose field belongs to another tracker.
            // The database's composite foreign key must reject this and roll back the entry insert.
            Entry otherTrackersEntryWithSameId = Entry.Rehydrate(
                entry.Id,
                otherTracker.Id,
                entry.Date);

            Response invalidResponse = new(
                otherTrackersEntryWithSameId,
                otherTracker,
                otherField);

            entry.AddResponse(invalidResponse);

            // Act & Assert
            Assert.Throws<SqliteException>(() => _repository.Add(entry));
            Assert.Empty(_repository.GetByTrackerId(ownerTracker.Id));
        }

        [Fact]
        public void Update_ShouldPersistDateAndResponseChangesWithoutChangingIdentifiers()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            FieldDefinition checkboxField = new("Completed", FieldType.Checkbox, 0);
            FieldDefinition textField = new("Notes", FieldType.Text, 1);
            tracker.AddField(checkboxField);
            tracker.AddField(textField);
            _trackerRepository.Add(tracker);

            Entry entry = new(
                tracker.Id,
                new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

            Response checkbox = new(entry, tracker, checkboxField);
            checkbox.SetValue(true);

            Response text = new(entry, tracker, textField);
            text.SetValue("Before update");

            entry.AddResponse(checkbox);
            entry.AddResponse(text);
            _repository.Add(entry);

            DateTimeOffset updatedDate = new(
                2026, 12, 11, 8, 30, 0, TimeSpan.FromHours(-5));

            entry.ChangeDate(updatedDate);
            checkbox.SetValue(false);
            text.Clear();

            // Act
            _repository.Update(entry);

            // Assert
            Entry result = Assert.Single(_repository.GetByTrackerId(tracker.Id));
            Assert.Equal(entry.Id, result.Id);
            Assert.Equal(updatedDate.ToUniversalTime(), result.Date);

            Response restoredCheckbox = Assert.Single(result.Responses, response => response.FieldDefinitionId == checkboxField.Id);
            Assert.Equal(checkbox.Id, restoredCheckbox.Id);
            Assert.True(restoredCheckbox.TryGetValue(out object? checkboxValue));
            Assert.Equal(false, checkboxValue);

            Response restoredText = Assert.Single(result.Responses, response => response.FieldDefinitionId == textField.Id);
            Assert.Equal(text.Id, restoredText.Id);
            Assert.False(restoredText.HasValue);
        }

        [Fact]
        public void Update_ShouldThrowWhenEntryDoesNotExist()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            _trackerRepository.Add(tracker);
            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);

            // Act & Assert
            Assert.Throws<KeyNotFoundException>(() => _repository.Update(entry));
        }

        [Fact]
        public void Remove_ShouldDeleteEntryAndCascadeItsResponses()
        {
            // Arrange
            Tracker tracker = new("Daily habits");
            FieldDefinition field = new("Completed", FieldType.Checkbox, 0);
            tracker.AddField(field);
            _trackerRepository.Add(tracker);

            Entry entry = new(tracker.Id, DateTimeOffset.UtcNow);
            entry.AddResponse(new Response(entry, tracker, field));
            _repository.Add(entry);

            // Act
            bool removed = _repository.Remove(entry.Id);
            bool removedAgain = _repository.Remove(entry.Id);

            // Assert
            Assert.True(removed);
            Assert.False(removedAgain);
            Assert.Empty(_repository.GetByTrackerId(tracker.Id));
            Assert.Equal(0L, ExecuteScalar(
                "SELECT COUNT(*) FROM Responses WHERE EntryId = $entryId;",
                ("$entryId", entry.Id.ToString("D"))));
        }

        [Fact]
        public void GetByTrackerId_ShouldReturnOnlyThatTrackersEntriesNewestFirst()
        {
            // Arrange
            Tracker firstTracker = new("First tracker");
            Tracker secondTracker = new("Second tracker");
            _trackerRepository.Add(firstTracker);
            _trackerRepository.Add(secondTracker);

            Entry older = new(
                firstTracker.Id,
                new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
            Entry newer = new(
                firstTracker.Id,
                new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));
            Entry other = new(
                secondTracker.Id,
                new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));

            _repository.Add(older);
            _repository.Add(other);
            _repository.Add(newer);

            // Act
            IReadOnlyList<Entry> result = _repository.GetByTrackerId(firstTracker.Id);

            // Assert
            Assert.Equal(2, result.Count);
            Assert.Equal(newer.Id, result[0].Id);
            Assert.Equal(older.Id, result[1].Id);
        }

        [Fact]
        public void GetByTrackerId_ShouldReturnEmptyListForUnknownTracker()
        {
            IReadOnlyList<Entry> result = _repository.GetByTrackerId(Guid.NewGuid());
            Assert.Empty(result);
        }

        private long ExecuteScalar(string sql, (string Name, object Value) parameter)
        {
            using SqliteConnection connection = _connectionFactory.CreateConnection();
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue(parameter.Name, parameter.Value);

            return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();

            if (Directory.Exists(_directoryPath))
            {
                Directory.Delete(_directoryPath, recursive: true);
            }
        }
    }
}
