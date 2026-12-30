using System;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Properties;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Base class for all components.
/// <br/>
/// Components are the fundamental building blocks of SimLynx's simulation, being the primary container for logic
/// and acting as an interface for its underlying data.
/// </summary>
/// <remarks>
/// Of note: do not confuse SimLynx components with that of components in an Entity-Component-System (ECS) architecture.
/// Components are much broader in scope than ECS components, with component *instances* being more analogous to
/// their ECS counterparts. SimLynx components can somewhat be compared to narrow-scoped systems.
/// </remarks>
/// <param name="ctx">The builder passed to the component for configuration.</param>
public abstract class Component(IComponentContextInfo ctx) : IPrototypeSubject
{
    /// <summary>
    /// The context of this component, which provides information about the component within its entity.
    /// </summary>
    protected IComponentContextInfo Context { get; } = ctx ?? throw new ArgumentNullException(nameof(ctx));

    /// <summary>
    /// The prototype of this component.
    /// </summary>
    [Configurable(false)]
    public IComponentPrototype Prototype => Context.Prototype;
    IPrototype IPrototypeSubject.Prototype => Prototype;

    /// <summary>
    /// Initializes this component, once every component of its entity has been constructed and every component
    /// reference has been bound.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Components are initialized bottom-up, so a component's children are initialized before it. Other components
    /// (such as siblings or parents) are constructed and bound, but are not necessarily initialized yet.
    /// </para>
    /// <para>
    /// Does nothing by default.
    /// </para>
    /// </remarks>
    protected internal virtual void Initialize() { }
}
