using System;
using System.Collections.Generic;

namespace SimLynx;

/// <summary>
/// Represents a set of tags.
/// </summary>
public interface ITagSet : IReadOnlySet<Identifier>, ITagFilter, IEquatable<ITagSet>
{
    /// <summary>
    /// Tags contained directly in this set.
    /// </summary>
    IReadOnlyCollection<Identifier> Tags { get; }

    /// <summary>
    /// Subsets contained in this set.
    /// </summary>
    public IReadOnlyCollection<ITagSet> SubSets { get; }
}
