using System;
using System.Diagnostics.CodeAnalysis;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Reference to a <typeparamref name="T"/> component on the same entity.
/// </summary>
/// <remarks>
/// Declared as a field of a component and declared as a dependency in its schema definition. The engine binds it once
/// every component of the entity has been constructed, before any is initialized: it is unbound during constructors,
/// and stays unbound if it is an optional dependency which was not satisfied.
/// </remarks>
/// <typeparam name="T">The type of the component, or base/interface it implements.</typeparam>
public readonly struct ComponentRef<T>
{
    private readonly T? component;

    internal ComponentRef(T component)
    {
        this.component = component ?? throw new ArgumentNullException(nameof(component));
        IsBound = true;
    }

    /// <summary>
    /// Whether this reference is bound to a component.
    /// </summary>
    public bool IsBound { get; }

    /// <summary>
    /// The component referenced by this <see cref="ComponentRef{T}"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// If the reference is not bound (during construction, or for an unsatisfied optional dependency).
    /// </exception>
    public T Component =>
        IsBound
            ? component!
            : throw new InvalidOperationException(
                $"The {typeof(T).Name} component reference is not bound: it is accessed during construction, or it is "
                    + "an optional dependency which was not satisfied."
            );

    /// <summary>
    /// Gets the referenced component, if this reference is bound.
    /// </summary>
    /// <param name="component">The referenced component, if bound.</param>
    /// <returns><see langword="true"/> if the reference is bound; otherwise, <see langword="false"/>.</returns>
    public bool TryGet([MaybeNullWhen(false)] out T component)
    {
        component = this.component!;
        return IsBound;
    }
}
