// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Application.Abstractions
{
    using System;
    using System.Collections.Generic;
    using SmallSteps.Domain.Entries;

    public interface IEntryRepository
    {
        void Add(Entry entry);
        bool Remove(Guid entryId);
        void Update(Entry entry);

        IReadOnlyList<Entry> GetByTrackerId(Guid trackerId);
    }
}
