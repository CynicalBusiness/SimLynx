using SimLynx.Simulation.ComponentModel.Graphs;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Information about a component within its entity, given to the component when it is constructed.
/// </summary>
public interface IComponentContextInfo
{
    /// <summary>
    /// The component's (most derived) prototype.
    /// </summary>
    public IComponentPrototype Prototype { get; }

    /// <summary>
    /// The name of the component: its child component slot name (component type and optional given name), or the
    /// entity prototype's name for an entity's root component.
    /// </summary>
    public Identifier Name { get; }

    /// <summary>
    /// The component's node in its entity's compiled component graph.
    /// </summary>
    public ComponentNode Node { get; }

    /// <summary>
    /// The component tree the component belongs to.
    /// </summary>
    /// <remarks>
    /// The tree is only complete once every component of the entity has been constructed: components must not access
    /// other components from their constructors, but may from <see cref="Component.Initialize"/> onwards.
    /// </remarks>
    public ComponentTree Tree { get; }
}
