using System;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Handle to a particular type of state on a component's instance.
/// </summary>
/// <typeparam name="TValue"></typeparam>
public readonly struct InstanceState<TValue>
    where TValue : notnull
{
    // TODO stub: the backing key is provisional until state declaration/binding is implemented
    /// <summary>
    /// The key of the state type and tag.
    /// </summary>
    public readonly TypeId<TValue> Key;

    /// <summary>
    /// The type of the state value.
    /// </summary>
    public Type Type => Key.Type;

    /// <summary>
    /// The tag (name) of the state.
    /// </summary>
    public Identifier Tag => Key.Id;
}
