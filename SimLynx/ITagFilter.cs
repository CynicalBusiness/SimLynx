namespace SimLynx;

/// <summary>
/// A filter which can be used to determine whether a given tag set matches certain criteria.
/// </summary>
public interface ITagFilter
{
    /// <summary>
    /// Determines whether the given <paramref name="tagSet"/> matches the criteria defined by this filter.
    /// </summary>
    /// <param name="tagSet">The tag set to check against the filter.</param>
    /// <returns><c>true</c> if the tag set matches the filter; otherwise, <c>false</c>.</returns>
    public bool Matches(ITagSet tagSet);
}
