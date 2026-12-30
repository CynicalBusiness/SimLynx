using System;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Base class for the schema definition of a <typeparamref name="TComponent"/> component type.
/// </summary>
/// <remarks>
/// <para>
/// Schema definitions are separate from their component type as they are applied during design, well before any
/// component is instantiated. They should be stateless and safe to replay.
/// </para>
/// <para>
/// Definitions should not subclass one another: the definitions of a component's base types are applied to the
/// component's schema automatically, in order from the oldest base type to the component type itself. Prefer
/// declaring them <see langword="sealed"/>.
/// </para>
/// </remarks>
/// <typeparam name="TComponent">The type of component.</typeparam>
public abstract class ComponentSchemaDefinition<TComponent> : IComponentSchemaDefinition<TComponent>
    where TComponent : Component
{
    /// <inheritdoc/>
    public Type ComponentType => typeof(TComponent);

    /// <inheritdoc/>
    public abstract void Configure(IComponentSchemaBuilder<TComponent> builder);
}
