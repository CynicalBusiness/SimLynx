using System;
using System.Collections.Generic;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Resolver that resolves <see cref="IComponentSchemaDefinition"/>s for component types.
/// </summary>
public interface IComponentSchemaDefinitionResolver
{
    /// <summary>
    /// Dynamically resolves <see cref="IComponentSchemaDefinition"/> instances for the given component type.
    /// </summary>
    /// <remarks>
    /// The definitions are returned for the base-most type (i.e. <see cref="Component"/>) first, in registration
    /// order, then so on for each more derived type, until the specified component type is reached.
    /// </remarks>
    /// <param name="componentType">The type of the component.</param>
    /// <returns>A collection of <see cref="IComponentSchemaDefinition"/> instances for the given component type.</returns>
    public IEnumerable<IComponentSchemaDefinition> GetDefinitions(Type componentType);

    /// <summary>
    /// Resolves <see cref="IComponentSchemaDefinition{TComponent}"/> instances for the given component type.
    /// </summary>
    /// <remarks>
    /// The definitions are returned for the base-most type (i.e. <see cref="Component"/>) first, in registration
    /// order, then so on for each more derived type, until the specified component type is reached.
    /// </remarks>
    /// <typeparam name="TComponent">The type of the component.</typeparam>
    /// <returns>
    /// A collection of <see cref="IComponentSchemaDefinition{TComponent}"/> instances for the given component type.
    /// </returns>
    public IEnumerable<IComponentSchemaDefinition<TComponent>> GetDefinitions<TComponent>()
        where TComponent : Component;
}
