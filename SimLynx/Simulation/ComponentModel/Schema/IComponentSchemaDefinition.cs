using System;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Generalized schema definition for some kind of component type.
/// </summary>
public interface IComponentSchemaDefinition
{
    /// <summary>
    /// The type of component this schema definition is for.
    /// </summary>
    public Type ComponentType { get; }
}

/// <summary>
/// Schema definition for a <typeparamref name="TComponent"/> component type.
/// </summary>
/// <remarks>
/// This interface is contravariant, so a definition for a component type is also a definition for all of its derived
/// component types. Implement it by extending <see cref="ComponentSchemaDefinition{TComponent}"/>.
/// </remarks>
/// <typeparam name="TComponent">The type of component.</typeparam>
public interface IComponentSchemaDefinition<in TComponent> : IComponentSchemaDefinition
    where TComponent : Component
{
    /// <summary>
    /// Configures the schema of the component type.
    /// </summary>
    /// <remarks>
    /// The <paramref name="builder"/> may be building the schema of a type derived from
    /// <typeparamref name="TComponent"/>.
    /// </remarks>
    /// <param name="builder">The builder to configure the component schema with.</param>
    public void Configure(IComponentSchemaBuilder<TComponent> builder);
}
