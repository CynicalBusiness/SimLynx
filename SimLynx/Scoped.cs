namespace SimLynx;

/// <summary>
/// A <typeparamref name="T"/> value with an associated scope <see cref="Identifier"/>.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Value">The value.</param>
/// <param name="Scope">The associated scope identifier.</param>
public readonly record struct Scoped<T>(T Value, Identifier Scope)
{
    /// <summary>
    /// Implicitly converts a <typeparamref name="T"/> value to a <see cref="Scoped{T}"/> with an empty scope.
    /// </summary>
    /// <param name="value">The value.</param>
    public static implicit operator Scoped<T>(T value) => new(value);

    /// <summary>
    /// Creates a new <see cref="Scoped{T}"/> with the given <paramref name="value"/> and an empty scope.
    /// </summary>
    /// <param name="value">The value.</param>
    public Scoped(T value)
        : this(value, Identifier.Empty) { }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{Scope}@{Value}";
    }
}
