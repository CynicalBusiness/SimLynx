using System;

namespace SimLynx;

/// <summary>
/// Extensions related to tags and tag sets.
/// </summary>
public static class TagExtensions
{
    extension(ITagSet @this)
    {
        /// <summary>
        /// Walks the subset tree of this tag set to ensure that the given <paramref name="candidate"/> is not contained
        /// anywhere in the tree, throwing an <see cref="ArgumentException"/> if it is.
        /// </summary>
        /// <remarks>
        /// Compares using reference equality.
        /// </remarks>
        /// <param name="candidate">The candidate tag set to check for cycles.</param>
        /// <param name="paramName">The name of the parameter that caused the exception.</param>
        /// <exception cref="ArgumentException">Thrown if the candidate is found within the subset tree.</exception>
        public void ThrowIfCyclic(ITagSet candidate, string? paramName = null)
        {
            if (ReferenceEquals(@this, candidate))
            {
                throw new ArgumentException($"Tag set {@this} cannot contain itself as a subset.", paramName);
            }

            foreach (var subSet in @this.SubSets)
            {
                subSet.ThrowIfCyclic(candidate, paramName);
            }
        }
    }
}
