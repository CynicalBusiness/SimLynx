using System;
using System.Linq.Expressions;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Builder for creating <see cref="IComponentSchema"/> instances.
/// </summary>
public interface IComponentSchemaBuilder<TComponent>
    where TComponent : Component
{
    /// <summary>
    /// Declares a dependency on another component type or interface.
    /// </summary>
    /// <typeparam name="TDependency">The type of the dependency.</typeparam>
    /// <param name="selector">An expression selecting the component reference property.</param>
    /// <returns>A builder for configuring the dependency.</returns>
    public IComponentDependencyBuilder<TDependency> Dependency<TDependency>(
        Expression<Func<TComponent, ComponentDep<TDependency>>> selector
    );
}
