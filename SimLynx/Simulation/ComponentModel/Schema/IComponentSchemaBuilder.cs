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
    /// Declares a <see cref="ComponentRef{T}"/> field as a dependency on another component type or interface.
    /// </summary>
    /// <remarks>
    /// Declaring the same field again (e.g. from the definition of a derived type) configures the same dependency.
    /// </remarks>
    /// <typeparam name="TDependency">The type of the dependency.</typeparam>
    /// <param name="member">
    /// The instance field declaring the component reference, declared by the component type or one of its base types.
    /// </param>
    /// <returns>A builder for configuring the dependency.</returns>
    /// <exception cref="ArgumentException">
    /// If <paramref name="member"/> is not an instance <see cref="ComponentRef{T}"/> field of
    /// <typeparamref name="TDependency"/> on the component type.
    /// </exception>
    public IComponentDependencyBuilder<TDependency> Dependency<TDependency>(MemberInfo member);

    /// <summary>
    /// Declares an <see cref="InstanceState{TValue}"/> field as an unmanaged state of the component.
    /// </summary>
    /// <remarks>
    /// Unmanaged states are the expected, fast path. Declaring the same field again (e.g. from the definition of a
    /// derived type) configures the same state, and must use the same style.
    /// </remarks>
    /// <typeparam name="TValue">The unmanaged type of the state value.</typeparam>
    /// <param name="member">
    /// The instance field declaring the state, declared by the component type or one of its base types.
    /// </param>
    /// <returns>A builder for configuring the state.</returns>
    /// <exception cref="ArgumentException">
    /// If <paramref name="member"/> is not an instance <see cref="InstanceState{TValue}"/> field of
    /// <typeparamref name="TValue"/> on the component type, or was already declared as a managed state.
    /// </exception>
    public IComponentStateBuilder<TValue, UnmanagedStateStyle> State<TValue>(MemberInfo member)
        where TValue : unmanaged;

    /// <summary>
    /// Declares an <see cref="InstanceState{TValue}"/> field as a managed state of the component.
    /// </summary>
    /// <remarks>
    /// Managed states are the escape hatch for values which cannot be unmanaged; prefer
    /// <see cref="State{TValue}(MemberInfo)"/> where possible. Declaring the same field again (e.g. from the definition
    /// of a derived type) configures the same state, and must use the same style.
    /// </remarks>
    /// <typeparam name="TValue">The type of the state value.</typeparam>
    /// <param name="member">
    /// The instance field declaring the state, declared by the component type or one of its base types.
    /// </param>
    /// <returns>A builder for configuring the state.</returns>
    /// <exception cref="ArgumentException">
    /// If <paramref name="member"/> is not an instance <see cref="InstanceState{TValue}"/> field of
    /// <typeparamref name="TValue"/> on the component type, or was already declared as an unmanaged state.
    /// </exception>
    public IComponentStateBuilder<TValue, ManagedStateStyle> ManagedState<TValue>(MemberInfo member)
        where TValue : notnull;
}
