using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace SimLynx;

/// <summary>
///     A thread-safe store of arbitrary metadata values, keyed by <see cref="TypeId{T}"/> (the value's type plus an
///     <see cref="Identifier"/>), so that multiple values of the same type can coexist under different IDs.
/// </summary>
public sealed class MetadataStore
{
    private readonly ConcurrentDictionary<(Type Type, Identifier Id), object?> values = new();

    /// <summary>
    ///     Gets the value for the given <paramref name="key"/>, creating and storing it with
    ///     <paramref name="valueFactory"/> if it does not exist yet.
    /// </summary>
    /// <remarks>
    ///     Under contention, <paramref name="valueFactory"/> may be invoked more than once, but only one result is
    ///     ever stored and returned.
    /// </remarks>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="key">The key of the value.</param>
    /// <param name="valueFactory">The factory used to create the value if it does not exist.</param>
    /// <returns>The existing or newly created value.</returns>
    public T GetOrAdd<T>(TypeId<T> key, Func<T> valueFactory)
    {
        ArgumentNullException.ThrowIfNull(valueFactory, nameof(valueFactory));
        return (T)values.GetOrAdd((typeof(T), key.Id), _ => valueFactory())!;
    }

    /// <summary>
    ///     Tries to get the value for the given <paramref name="key"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="key">The key of the value.</param>
    /// <param name="value">The value, if found.</param>
    /// <returns><see langword="true"/> if a value exists for the key; otherwise, <see langword="false"/>.</returns>
    public bool TryGetValue<T>(TypeId<T> key, [MaybeNullWhen(false)] out T value)
    {
        if (values.TryGetValue((typeof(T), key.Id), out var obj))
        {
            value = (T)obj!;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    ///     Sets the value for the given <paramref name="key"/>, replacing any existing value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="key">The key of the value.</param>
    /// <param name="value">The value to store.</param>
    public void Set<T>(TypeId<T> key, T value)
    {
        values[(typeof(T), key.Id)] = value;
    }

    /// <summary>
    ///     Removes the value for the given <paramref name="key"/>, if any.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="key">The key of the value.</param>
    /// <returns><see langword="true"/> if a value was removed; otherwise, <see langword="false"/>.</returns>
    public bool Remove<T>(TypeId<T> key)
    {
        return values.TryRemove((typeof(T), key.Id), out _);
    }
}
