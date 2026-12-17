// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DomainTest.TrackersTest
{
    using System;
    using SmallSteps.Domain.Trackers;
    using Xunit;

    public sealed class TrackerDetailsTest
    {
        [Fact]
        public void Constructor_ShouldInitializePresentationDetails()
        {
            Tracker tracker = new("Vocalisation", "🗣️", "Daily voice practice.");

            Assert.Equal("🗣️", tracker.Icon);
            Assert.Equal("Daily voice practice.", tracker.Description);
        }

        [Fact]
        public void Constructor_ShouldUseDefaultIconWhenIconIsBlank()
        {
            Tracker tracker = new("Vocalisation", "  ", string.Empty);

            Assert.Equal("✨", tracker.Icon);
            Assert.Equal(string.Empty, tracker.Description);
        }

        [Fact]
        public void UpdateDetails_ShouldTrimAndUpdatePresentationDetails()
        {
            Tracker tracker = new("Old name");

            tracker.UpdateDetails(
                "  Vocalisation  ",
                "  🗣️  ",
                "  Daily voice practice.  ");

            Assert.Equal("Vocalisation", tracker.Name);
            Assert.Equal("🗣️", tracker.Icon);
            Assert.Equal("Daily voice practice.", tracker.Description);
        }

        [Fact]
        public void UpdateDetails_ShouldUseDefaultIconWhenTheNewIconIsBlank()
        {
            Tracker tracker = new("Old name", "📖", "Old description");

            tracker.UpdateDetails("New name", "  ", "New description");

            Assert.Equal("✨", tracker.Icon);
            Assert.Equal("New name", tracker.Name);
        }

        [Fact]
        public void UpdateDetails_ShouldRejectInvalidNameWithoutChangingDetails()
        {
            Tracker tracker = new("Old name", "📖", "Old description");

            Assert.Throws<ArgumentException>(() => tracker.UpdateDetails(
                " ",
                "🗣️",
                "New description"));

            Assert.Equal("Old name", tracker.Name);
            Assert.Equal("📖", tracker.Icon);
            Assert.Equal("Old description", tracker.Description);
        }

        [Fact]
        public void Rehydrate_ShouldRestorePresentationDetails()
        {
            Guid trackerId = Guid.NewGuid();

            Tracker tracker = Tracker.Rehydrate(
                trackerId,
                "Vocalisation",
                "🗣️",
                "Daily voice practice.",
                false,
                []);

            Assert.Equal(trackerId, tracker.Id);
            Assert.Equal("🗣️", tracker.Icon);
            Assert.Equal("Daily voice practice.", tracker.Description);
        }
    }
}