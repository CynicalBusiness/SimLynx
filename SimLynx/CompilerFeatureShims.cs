/*
 * Auto-generated set of shims for compiler features not present in .NET Standard 2.1.
 */

#if NETSTANDARD && !NO_COMPILER_FEATURE_SHIMS
#pragma warning disable IDE0130
#pragma warning disable CS1591

namespace System.Collections.Generic
{
    // polyfill IReadOnlySet<T> for .NET Standard
    public interface IReadOnlySet<T> : IReadOnlyCollection<T>
    {
        bool Contains(T item);
        bool IsProperSubsetOf(IEnumerable<T> other);
        bool IsProperSupersetOf(IEnumerable<T> other);
        bool IsSubsetOf(IEnumerable<T> other);
        bool IsSupersetOf(IEnumerable<T> other);
        bool Overlaps(IEnumerable<T> other);
        bool SetEquals(IEnumerable<T> other);
    }
}

#endif
