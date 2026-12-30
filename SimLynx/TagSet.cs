using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace SimLynx;

/// <summary>
/// Immutable set of tags, which may contain other tag sets as subsets.
/// </summary>
public class TagSet : ITagSet
{
    private readonly ImmutableHashSet<Identifier> _allTags;

    /// <summary>
    /// Creates a new tag set with the given tags and subsets.
    /// </summary>
    /// <param name="tags">The tags to include in the set.</param>
    /// <param name="subSets">The subsets to include in the set.</param>
    public TagSet(IEnumerable<Identifier> tags, IEnumerable<ITagSet> subSets)
    {
        Tags = ImmutableHashSet.CreateRange(tags);
        SubSets = ImmutableHashSet.CreateRange(subSets);

        var builder = ImmutableHashSet.CreateBuilder<Identifier>();
        builder.UnionWith(Tags);
        foreach (var subSet in SubSets)
        {
            builder.UnionWith(subSet.Tags);
        }

        _allTags = builder.ToImmutable();
    }

    /// <summary>
    /// Creates a new tag set with the given tags.
    /// </summary>
    /// <param name="tags">The tags to include in the set.</param>
    public TagSet(IEnumerable<Identifier> tags)
        : this(tags, []) { }

    /// <summary>
    /// Creates a new tag set with the given tags.
    /// </summary>
    /// <param name="tags">The tags to include in the set.</param>
    public TagSet(params Identifier[] tags)
        : this(tags, []) { }

    /// <inheritdoc/>
    public IReadOnlyCollection<Identifier> Tags { get; }

    /// <inheritdoc/>
    public IReadOnlyCollection<ITagSet> SubSets { get; }

    /// <inheritdoc/>
    public int Count => _allTags.Count;

    /// <inheritdoc/>
    public IEnumerator<Identifier> GetEnumerator()
    {
        return _allTags.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public bool Equals(ITagSet? other)
    {
        if (other is null)
        {
            return false;
        }

        return _allTags.SetEquals(other.Tags);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is ITagSet other && Equals(other);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return _allTags.GetHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"({string.Join(",", Tags)}[{string.Join(",", SubSets)}])";
    }

    /// <inheritdoc/>
    public bool Contains(Identifier item)
    {
        return _allTags.Contains(item);
    }

    /// <inheritdoc/>
    public bool IsProperSubsetOf(IEnumerable<Identifier> other)
    {
        return _allTags.IsProperSubsetOf(other);
    }

    /// <inheritdoc/>
    public bool IsProperSupersetOf(IEnumerable<Identifier> other)
    {
        return _allTags.IsProperSupersetOf(other);
    }

    /// <inheritdoc/>
    public bool IsSubsetOf(IEnumerable<Identifier> other)
    {
        return _allTags.IsSubsetOf(other);
    }

    /// <inheritdoc/>
    public bool IsSupersetOf(IEnumerable<Identifier> other)
    {
        return _allTags.IsSupersetOf(other);
    }

    /// <inheritdoc/>
    public bool Overlaps(IEnumerable<Identifier> other)
    {
        return _allTags.Overlaps(other);
    }

    /// <inheritdoc/>
    public bool SetEquals(IEnumerable<Identifier> other)
    {
        return _allTags.SetEquals(other);
    }

    /// <inheritdoc/>
    public bool Matches(ITagSet tagSet)
    {
        if (tagSet is null)
        {
            return false;
        }

        return IsSupersetOf(tagSet.Tags);
    }
}
