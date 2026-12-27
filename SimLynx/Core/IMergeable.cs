namespace SimLynx.Core;

/// <summary>
///     Indicates an object can have a <typeparamref name="T"/> object merged into it.
/// </summary>
/// <typeparam name="T">The type of the object that can be merged into this instance.</typeparam>
public interface IMergeable<in T>
{
    /// <summary>
    ///     Merges the specified <paramref name="other"/> object into this instance.
    /// </summary>
    /// <param name="other">The object to merge into this instance.</param>
    /// <returns>
    ///     <see langword="true"/> if the merge was able to be performed; otherwise, <see langword="false"/>.
    /// </returns>
    public bool Merge(T other);
}
