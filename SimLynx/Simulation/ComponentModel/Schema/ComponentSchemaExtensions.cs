using System;
using System.Linq.Expressions;
using System.Reflection;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Extension methods related to component schemas and builders.
/// </summary>
public static class ComponentSchemaExtensions
{
    extension<TComponent>(IComponentSchemaBuilder<TComponent> @this)
        where TComponent : Component
    {
        /// <summary>
        /// Declares a <see cref="ComponentRef{T}"/> field as a dependency on another component type or interface.
        /// </summary>
        /// <typeparam name="TDependency">The type of the dependency.</typeparam>
        /// <param name="selector">An expression directly selecting the component reference field.</param>
        /// <returns>A builder for configuring the dependency.</returns>
        /// <exception cref="ArgumentException">If <paramref name="selector"/> does not directly select a field.</exception>
        public IComponentDependencyBuilder<TDependency> Dependency<TDependency>(
            Expression<Func<TComponent, ComponentRef<TDependency>>> selector
        ) => @this.Dependency<TDependency>(GetSelectedField(selector));

        /// <summary>
        /// Declares an <see cref="InstanceState{TValue}"/> field as an unmanaged state of the component: the expected,
        /// fast path.
        /// </summary>
        /// <typeparam name="TValue">The unmanaged type of the state value.</typeparam>
        /// <param name="selector">An expression directly selecting the state field.</param>
        /// <returns>A builder for configuring the state.</returns>
        /// <exception cref="ArgumentException">If <paramref name="selector"/> does not directly select a field.</exception>
        public IComponentStateBuilder<TValue, UnmanagedStateStyle> State<TValue>(
            Expression<Func<TComponent, InstanceState<TValue>>> selector
        )
            where TValue : unmanaged => @this.State<TValue>(GetSelectedField(selector));

        /// <summary>
        /// Declares an <see cref="InstanceState{TValue}"/> field as a managed state of the component: the escape hatch
        /// for values which cannot be unmanaged.
        /// </summary>
        /// <typeparam name="TValue">The type of the state value.</typeparam>
        /// <param name="selector">An expression directly selecting the state field.</param>
        /// <returns>A builder for configuring the state.</returns>
        /// <exception cref="ArgumentException">If <paramref name="selector"/> does not directly select a field.</exception>
        public IComponentStateBuilder<TValue, ManagedStateStyle> ManagedState<TValue>(
            Expression<Func<TComponent, InstanceState<TValue>>> selector
        )
            where TValue : notnull => @this.ManagedState<TValue>(GetSelectedField(selector));
    }

    private static FieldInfo GetSelectedField(LambdaExpression selector)
    {
        ArgumentNullException.ThrowIfNull(selector, nameof(selector));

        if (
            selector.Body is not MemberExpression { Member: FieldInfo field } memberExpr
            || memberExpr.Expression != selector.Parameters[0]
        )
        {
            throw new ArgumentException(
                $"The selector must directly select a field of the component, but was '{selector}'.",
                nameof(selector)
            );
        }

        return field;
    }

    extension<TDependency>(IComponentDependencyBuilder<TDependency> @this)
    {
        /// <summary>
        /// Sets the dependency resolution mode for the dependency.
        /// </summary>
        /// <param name="mode">The dependency resolution mode to apply.</param>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> WithMode(DependencyResolutionModes mode)
        {
            return @this.WithMode(_ => mode);
        }

        /// <summary>
        /// Marks the dependency as required.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> Required(bool required = true)
        {
            return @this.WithMode(modes =>
                required ? modes | DependencyResolutionModes.Required : modes & ~DependencyResolutionModes.Required
            );
        }

        /// <summary>
        /// Marks the dependency as optional.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> Optional()
        {
            return @this.Required(false);
        }

        /// <summary>
        /// Marks the dependency as exact, meaning the dependency type must be satisfied exactly, and not by a subtype or implementation.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> Exact(bool exact = true)
        {
            return @this.WithMode(modes =>
                exact ? modes | DependencyResolutionModes.Exact : modes & ~DependencyResolutionModes.Exact
            );
        }

        /// <summary>
        /// Marks the dependency as loose, meaning the dependency type may be satisfied by a subtype or implementation.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> Loose()
        {
            return @this.Exact(false);
        }

        /// <summary>
        /// Marks the dependency as explicit, meaning the dependency must be satisfied explicitly, even when JIT resolution could otherwise satisfy it.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> Explicit(bool @explicit = true)
        {
            return @this.WithMode(modes =>
                @explicit ? modes | DependencyResolutionModes.Explicit : modes & ~DependencyResolutionModes.Explicit
            );
        }

        /// <summary>
        /// Marks the dependency as implicit, meaning the dependency may be satisfied implicitly by JIT resolution.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> Implicit()
        {
            return @this.Explicit(false);
        }

        /// <summary>
        /// Applies a selector that selects the parent component of the component that owns this dependency.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> FromParent()
        {
            return @this.From(ParentSelector.Instance);
        }

        /// <summary>
        /// Applies a selector that selects the ancestors of the component that owns this dependency. That is, this
        /// component's parent, grandparent, great-grandparent, etc.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> FromParents()
        {
            return @this.From(AncestorsSelector.Instance);
        }

        /// <summary>
        /// Applies a selector that selects the children of the component that owns this dependency.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> FromChildren()
        {
            return @this.From(ConnectedSelector.Instance);
        }

        /// <summary>
        /// Applies a selector that selects the siblings of the component that owns this dependency. that is, components
        /// that share the same parent.
        /// </summary>
        /// <returns>The builder instance.</returns>
        public IComponentDependencyBuilder<TDependency> FromSiblings()
        {
            return @this.From(SiblingSelector.Instance);
        }
    }

    extension(IComponentDependency @this) { }
}
