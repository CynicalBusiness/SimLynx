using System;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Resolver for component schemas.
/// </summary>
/// <remarks>
/// A component type has a single schema, compiled from the schema definitions of the type and each of its base types.
/// </remarks>
public interface IComponentSchemaResolver
{
    /// <summary>
    /// Gets the schema for the given <paramref name="componentType"/>.
    /// </summary>
    /// <param name="componentType">The type of the component.</param>
    /// <returns>The schema for the component type.</returns>
    public IComponentSchema GetSchema(Type componentType);
}

/// <summary>
/// Resolver for the <typeparamref name="TComponent"/> component schema.
/// </summary>
/// <remarks>
/// A component type has a single schema, compiled from the schema definitions of the type and each of its base types.
/// </remarks>
/// <typeparam name="TComponent">The type of the component.</typeparam>
public interface IComponentSchemaResolver<TComponent>
    where TComponent : Component
{
    /// <summary>
    /// Gets the schema for the <typeparamref name="TComponent"/> component type.
    /// </summary>
    /// <returns>The schema for the component type.</returns>
    public IComponentSchema<TComponent> GetSchema();
}
