using System;
using System.Reflection;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Information about a state member.
/// </summary>
/// <param name="StateType">The type of the state value.</param>
/// <param name="Tag">The tag (name) of the state.</param>
/// <param name="Member">The member info of the state field or property.</param>
public record InstanceStateInfo(Type StateType, Identifier Tag, MemberInfo Member);
