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
    public MemberInfo Source { get; }
}
