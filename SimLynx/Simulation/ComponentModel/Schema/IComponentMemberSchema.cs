using System;
using System.Reflection;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// A schema about a specific member on a component's schema.
/// </summary>
public interface IComponentMemberSchema
{
    /// <summary>
    /// The member this schema describes.
    /// </summary>
    /// <remarks>
    /// Members are identified by their declaring type and name, so a member declared by a base type never collides with
    /// a same-named member of a derived type.
    /// </remarks>
    public MemberInfo Source { get; }

    /// <summary>
    /// The name of the member.
    /// </summary>
    public string Name => Source.Name;

    /// <summary>
    /// The component type which declares the member.
    /// </summary>
    public Type DeclaringType => Source.DeclaringType!;
}
