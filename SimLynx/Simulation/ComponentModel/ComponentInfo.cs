using System;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Static contextual information about a component in an entity tree.
/// </summary>
public class ComponentInfo
{
    internal ComponentInfo(GraphAddress address, Type componentType)
    {
        ArgumentNullException.ThrowIfNull(componentType, nameof(componentType));
        if (!componentType.IsClass || componentType.IsAbstract || !componentType.IsAssignableTo(typeof(Component)))
            throw new ArgumentException(
                $"The type {componentType} is not a valid concrete component class type.",
                nameof(componentType)
            );

        Address = address;
        ComponentType = componentType;
    }

    /// <summary>
    /// The concrete component class type this info describes.
    /// </summary>
    public Type ComponentType { get; }

    /// <summary>
    /// The name of the component.
    /// </summary>
    /// <remarks>
    /// Not required to be unique among its siblings.
    /// </remarks>
    public Symbol Name { get; init; }

    /// <summary>
    /// The address of the component within its entity tree.
    /// </summary>
    public GraphAddress Address { get; }
}
