using System;

namespace SimLynx;

/// Helpers for creating and working with <see cref="TypeKey{T}"/>s.
public static class TypeKey
{
    /// <summary>
    ///     Gets the <see cref="TypeKey{T}"/> for the <typeparamref name="T"/> type.
    /// </summary>
    /// <typeparam name="T">The type for which to get the type key.</typeparam>
    /// <returns>The <see cref="TypeKey{T}"/> for the specified type.</returns>
    public static TypeKey<T> Of<T>()
    {
        return default;
    }
}

/// <summary>
///     Represents a key backed by a <typeparamref name="T"/> <see cref="Type"/>.
/// </summary>
/// <remarks>
///     This value essentially allows storing a generic type parameter as a value "at rest" without losing the type
///     information or safety.
/// </remarks>
/// <typeparam name="T">The underlying type.</typeparam>
public readonly record struct TypeKey<T>
{
    /// <summary>
    /// A <typeparamref name="T"/> type key with an empty ID.
    /// </summary>
    public static readonly TypeKey<T> Default = default;

    /// <summary>
    ///     The underlying type stored in this key.
    /// </summary>
    public Type Type => typeof(T);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return Type.GetHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return Type.ToString();
    }
}
