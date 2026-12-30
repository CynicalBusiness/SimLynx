using System;
using System.Collections.Generic;
using System.Reflection;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// The frozen, compiled schema of a <typeparamref name="TComponent"/> component type.
/// </summary>
/// <typeparam name="TComponent">The type of the component.</typeparam>
internal sealed class ComponentSchema<TComponent>(
    IReadOnlyList<IComponentStateSchema> states,
    IReadOnlyList<IComponentDependency> dependencies
) : IComponentSchema<TComponent>
    where TComponent : Component
{
    /// <inheritdoc/>
    public Type ComponentType => typeof(TComponent);

    /// <inheritdoc/>
    public IReadOnlyList<IComponentStateSchema> States { get; } = states;

    /// <inheritdoc/>
    public IReadOnlyList<IComponentDependency> Dependencies { get; } = dependencies;

    /// <inheritdoc/>
    public override string ToString() => $"ComponentSchema<{typeof(TComponent).Name}>";
}

/// <summary>
/// Schema of an <see cref="InstanceState{TValue}"/> member.
/// </summary>
internal sealed record ComponentStateSchema(MemberInfo Source, Type StateType, Identifier Tag, bool IsUnmanaged)
    : IComponentStateSchema
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"{(IsUnmanaged ? "Unmanaged" : "Managed")}State<{StateType.Name}>({Source.DeclaringType?.Name}.{Source.Name})";
}

/// <summary>
/// Schema of a <see cref="ComponentRef{T}"/> member.
/// </summary>
internal sealed record ComponentDependency(
    MemberInfo Source,
    Type DependencyType,
    DependencyResolutionModes ResolutionMode,
    IReadOnlyList<IGraphSelector> Selectors
) : IComponentDependency
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"Dependency<{DependencyType.Name}>({Source.DeclaringType?.Name}.{Source.Name}, {ResolutionMode})";
}
