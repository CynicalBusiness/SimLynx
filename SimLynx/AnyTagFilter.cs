namespace SimLynx;

/// <summary>
/// Tag filter which matches any non-null tag set. Matches if the tag set is non-empty or if
/// <see cref="MatchesEmpty"/> is <see langword="true"/>.
/// </summary>
public class AnyTagFilter() : ITagFilter
{
    /// <summary>
    /// Indicates if this filter should match empty tag sets.
    /// </summary>
    public bool MatchesEmpty { get; init; } = false;

    /// <inheritdoc/>
    public bool Matches(ITagSet tagSet)
    {
        if (tagSet is null)
        {
            return false;
        }

        return tagSet.Count > 0 || MatchesEmpty;
    }
}
