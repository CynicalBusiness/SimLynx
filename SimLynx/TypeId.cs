using System;

namespace SimLynx;

/// <summary>
///     Represents the combination of an <see cref="Identifier"/> and a <see cref="TypeKey{T}"/> to identify a type
///     in a specific context.
/// </summary>
/// <typeparam name="T">The type associated with this key.</typeparam>
/// <param name="Id">The ID of the type</param>
public readonly record struct TypeId<T>(Identifier Id)
{
    /// <summary>
    ///     Implicitly converts an <see cref="Identifier"/> to a <see cref="TypeId{T}"/> with the
    ///     given <paramref name="id"/> in contexts where the type can be inferred from the usage of the key.
    /// </summary>
    /// <param name="id">The identifier of the type.</param>
    public static implicit operator TypeId<T>(Identifier id) => new(id);

    /// <summary>
    ///     The <see cref="TypeKey{T}"/> component of this key.
    /// </summary>
    public TypeKey<T> Key => TypeKey.Of<T>();

    /// <summary>
    ///     The <see cref="Type"/> of this key.
    /// </summary>
    public Type Type => Key.Type;
}
