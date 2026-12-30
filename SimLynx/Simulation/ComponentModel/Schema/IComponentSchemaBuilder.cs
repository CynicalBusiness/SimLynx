using System;
using System.Reflection;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Generalized builder for creating <see cref="IComponentSchema"/> instances.
/// </summary>
public interface IComponentSchemaBuilder
{
    /// <summary>
    /// The concrete type of component whose schema is being built.
    /// </summary>
    /// <remarks>
    /// This may be a type derived from the type a given schema definition is for.
    /// </remarks>
    public Type ComponentType { get; }
}

/// <summary>
/// Builder for creating the <see cref="IComponentSchema"/> of a <typeparamref name="TComponent"/> component type.
/// </summary>
/// <remarks>
/// <para>
/// This interface is covariant, so a single builder for a component type can be passed to the schema definitions of
/// each of its base types.
/// </para>
/// <para>
/// Members must remain variance-safe. Strongly-typed conveniences which are not (such as those taking an
/// <see cref="System.Linq.Expressions.Expression{TDelegate}"/> of <typeparamref name="TComponent"/>) are provided as
/// extension methods in <see cref="ComponentSchemaExtensions"/> over the primitives here.
/// </para>
/// </remarks>
/// <typeparam name="TComponent">The type of component.</typeparam>
public interface IComponentSchemaBuilder<out TComponent> : IComponentSchemaBuilder
    where TComponent : Component
{
    /// <summary>
    /// Declares a dependency on another component type or interface.
    /// </summary>
    /// <typeparam name="TDependency">The type of the dependency.</typeparam>
    /// <param name="member">The field or property declaring the component reference.</param>
    /// <returns>A builder for configuring the dependency.</returns>
    public IComponentDependencyBuilder<TDependency> Dependency<TDependency>(MemberInfo member);
}
