using System;
using System.Collections.Generic;

namespace SimLynx.Core.Collections;

/// <summary>
///     Represents a mutable dictionary of context values, keyed by their type. All values are ensured to be
///     assignable to their respective type keys, which itself is constrained by the upper <typeparamref name="TLimit"/>
///     limit type.
/// </summary>
/// <typeparam name="TLimit">The upper bound type for the context values.</typeparam>
public interface ITypedDictionary<TLimit>
    : IReadOnlyTypedDictionary<TLimit>,
        IDictionary<Type, TLimit>,
        IMergeable<IReadOnlyTypedDictionary<TLimit>>
{
    /// <summary>
    ///     Adds a new value associated with the specified <paramref name="type"/> to the dictionary. If a value
    ///     already exists for the specified type, an exception will be thrown.
    /// </summary>
    /// <typeparam name="T">The type of the context value.</typeparam>
    /// <param name="value">The context value to add.</param>
    /// <param name="type">The type key representing the context value type.</param>
    public void Add<T>(T value, TypeKey<T> type = default)
        where T : TLimit;

    /// <summary>
    ///     Sets the value associated with the specified <paramref name="type"/> in the dictionary. If a value already
    ///     exists for the specified type, it will be replaced.
    /// </summary>
    /// <typeparam name="T">The type of the context value.</typeparam>
    /// <param name="value">The context value to set.</param>
    /// <param name="type">The type key representing the context value type.</param>
    public void Set<T>(T value, TypeKey<T> type = default)
        where T : TLimit;

    /// <summary>
    ///     Removes the value associated with the specified <paramref name="type"/> from the dictionary.
    /// </summary>
    /// <typeparam name="T">The type of the context value.</typeparam>
    /// <param name="type">The type key representing the context value type.</param>
    /// <returns>
    ///     <see langword="true"/> if the value was found and successfully removed; otherwise, <see langword="false"/>.
    /// </returns>
    public bool Remove<T>(TypeKey<T> type = default)
        where T : TLimit;
}
