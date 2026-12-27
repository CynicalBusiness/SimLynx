using System;
using System.Collections.Generic;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Resolver for component schemas.
/// </summary>
public interface IComponentSchemaResolver
{
    /// <summary>
    /// Gets an enumerate of all schemas, starting from the most specific, for the given
    /// <paramref name="componentType"/>.
    /// </summary>
    /// <param name="componentType"></param>
    /// <returns>An enumerable of all schemas for the specified component type.</returns>
    public IEnumerable<IComponentSchema> GetSchemas(Type componentType);

    /// <summary>
    /// Gets an enumerate of all schemas, starting from the most specific, for the
    /// <typeparamref name="TComponent"/> component.
    /// </summary>
    /// <typeparam name="TComponent">The type of the component.</typeparam>
    /// <returns>An enumerable of all schemas for the specified component type.</returns>
    public IEnumerable<IComponentSchema> GetSchemas<TComponent>()
        where TComponent : Component
    {
        return GetSchemas(typeof(TComponent));
    }
}

/// <summary>
/// Resolver for <typeparamref name="TComponent"/> component schemas.
/// </summary>
/// <typeparam name="TComponent"></typeparam>
public interface IComponentSchemaResolver<TComponent>
    where TComponent : Component
{
    /// <summary>
    /// Gets an enumerate of all schemas, starting from the most specific, for the
    /// <typeparamref name="TComponent"/> component.
    /// </summary>
    /// <returns>The enumerable of all schemas for the specified component type.</returns>
    public IEnumerable<IComponentSchema> GetSchemas();
}
