using System;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Builder for creating <see cref="IComponentDependency"/> instances.
/// </summary>
/// <typeparam name="TDependency">The type of the dependency.</typeparam>
public interface IComponentDependencyBuilder<out TDependency>
{
    /// <summary>
    /// Applies a selector that may be used to select candidates to satisfy the dependency.
    /// </summary>
    /// <param name="selector">The selector to apply.</param>
    /// <returns>The builder instance.</returns>
    public IComponentDependencyBuilder<TDependency> From(IGraphSelector selector);

    /// <summary>
    /// Applies the specified dependency resolution modes to the dependency.
    /// </summary>
    /// <param name="modesFunc">A function that takes the current dependency resolution modes and returns the new modes to apply.</param>
    /// <returns>The builder instance.</returns>
    public IComponentDependencyBuilder<TDependency> WithMode(
        Func<DependencyResolutionModes, DependencyResolutionModes> modesFunc
    );
}
