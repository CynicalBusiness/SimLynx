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
    /// The states declared by the schema definitions of this component type, in declaration order (the definitions of
    /// the oldest base type first).
    /// </summary>
    public IReadOnlyList<IComponentStateSchema> States { get; }

    /// <summary>
    /// The dependencies declared by the schema definitions of this component type on other component types, in
    /// declaration order (the definitions of the oldest base type first).
    /// </summary>
    public IReadOnlyList<IComponentDependency> Dependencies { get; }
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
