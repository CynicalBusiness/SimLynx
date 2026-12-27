using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace SimLynx.Core.Collections;

/// <summary>
///     Represents a read-only dictionary of context values, keyed by their type. All values are ensured to be
///     assignable to their respective type keys, which itself is constrained by the upper <typeparamref name="TLimit"/>
///     limit type.
/// </summary>
/// <typeparam name="TLimit">The upper bound type for the context values.</typeparam>
public interface IReadOnlyTypedDictionary<TLimit> : IReadOnlyDictionary<Type, TLimit>
{
    /// <summary>
    ///     Determines whether the dictionary contains a value for the specified <paramref name="type"/>.
    /// </summary>
    /// <typeparam name="T">The type of the context value.</typeparam>
    /// <param name="type">The type key representing the context value type.</param>
    /// <returns>
    ///     <see langword="true"/> if the dictionary contains a value for the specified type;
    ///     otherwise, <see langword="false"/>.
    /// </returns>
    public bool ContainsKey<T>(TypeKey<T> type = default)
        where T : TLimit;

    /// <summary>
    ///     Attempts to retrieve the value associated with the specified <paramref name="type"/> from the dictionary.
    /// </summary>
    /// <typeparam name="T">The type of the context value.</typeparam>
    /// <param name="value">
    ///     When this method returns, contains the value associated with the specified type, if the key is found;
    ///     otherwise, the default value for the type.
    /// </param>
    /// <param name="type">The type key representing the context value type.</param>
    /// <returns>
    ///     <see langword="true"/> if the dictionary contains a value for the specified type;
    ///     otherwise, <see langword="false"/>.
    /// </returns>
    public bool TryGetValue<T>([MaybeNullWhen(false)] out T value, TypeKey<T> type = default)
        where T : TLimit;
}
