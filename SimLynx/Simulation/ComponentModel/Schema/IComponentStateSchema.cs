using System;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Schema describing a state (an <see cref="InstanceState{TValue}"/> member) on a component.
/// </summary>
public interface IComponentStateSchema : IComponentMemberSchema
{
    /// <summary>
    /// The type of the state value.
    /// </summary>
    public Type StateType { get; }

    /// <summary>
    /// The tag (name) of the state.
    /// </summary>
    public Identifier Tag { get; }

    /// <summary>
    /// Whether the state was declared as an unmanaged state (<see cref="UnmanagedStateStyle"/>) rather than a managed
    /// one (<see cref="ManagedStateStyle"/>).
    /// </summary>
    public bool IsUnmanaged { get; }
}
