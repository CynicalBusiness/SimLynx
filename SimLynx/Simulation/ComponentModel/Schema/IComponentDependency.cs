using System.Collections.Generic;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Represents a dependency on another component.
/// </summary>
public interface IComponentDependency : IComponentMemberSchema
{
    /// <summary>
    /// The dependency resolution mode for this dependency.
    /// </summary>
    public DependencyResolutionModes ResolutionMode { get; }

    /// <summary>
    /// Enumerates all selectors that can be used to select candidate components.
    /// </summary>
    /// <remarks>
    /// The selectors should be searched in order they are returned from this property.
    /// <br/>
    /// Note: Selectors do not necessarily return valid components for this dependency, only candidates.
    /// </remarks>
    public IEnumerable<IGraphSelector> Selectors { get; }
}
