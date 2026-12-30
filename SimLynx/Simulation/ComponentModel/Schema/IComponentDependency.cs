using System;
using System.Collections.Generic;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Represents a dependency on another component, declared by a <see cref="ComponentRef{T}"/> member.
/// </summary>
public interface IComponentDependency : IComponentMemberSchema
{
    /// <summary>
    /// The type of component (or base type/interface of one) which satisfies this dependency.
    /// </summary>
    public Type DependencyType { get; }

    /// <summary>
    /// The dependency resolution mode for this dependency.
    /// </summary>
    public DependencyResolutionModes ResolutionMode { get; }

    /// <summary>
    /// All selectors that can be used to select candidate components.
    /// </summary>
    /// <remarks>
    /// The selectors should be searched in order. If no selectors were configured, this contains only the
    /// <see cref="SiblingSelector"/>.
    /// <br/>
    /// Note: Selectors do not necessarily return valid components for this dependency, only candidates.
    /// </remarks>
    public IReadOnlyList<IGraphSelector> Selectors { get; }
}
