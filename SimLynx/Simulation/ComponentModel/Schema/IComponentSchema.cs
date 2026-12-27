using System;
using System.Collections.Generic;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Generalized information about some kind of component type.
/// </summary>
public interface IComponentSchema
{
    /// <summary>
    /// The type of component this information is for.
    /// </summary>
    public Type ComponentType { get; }

    /// <summary>
    /// The dependencies of this component type on other component types.
    /// </summary>
    public IReadOnlyCollection<IComponentDependency> Dependencies { get; }
}

/// <summary>
/// Information and configuration about a <typeparamref name="TComponent"/> component type.
/// </summary>
/// <typeparam name="TComponent">The type of the component.</typeparam>
public interface IComponentSchema<out TComponent> : IComponentSchema
    where TComponent : Component
{
    Type IComponentSchema.ComponentType => typeof(TComponent);
}
