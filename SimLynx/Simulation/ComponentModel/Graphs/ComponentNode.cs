using System;
using System.Collections.Generic;
using System.Linq;
using SimLynx.Core.NodeGraphs;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Prototyping;
using SimLynx.Simulation.ComponentModel.Schema;

namespace SimLynx.Simulation.ComponentModel.Graphs;

/// <summary>
/// A node of a <see cref="ComponentGraph"/>: one component in an entity's compiled component tree.
/// </summary>
/// <remarks>
/// Nodes are immutable once their graph has been compiled.
/// </remarks>
public sealed class ComponentNode
{
    private IReadOnlyList<ComponentNode> children = [];
    private IReadOnlyList<ComponentDependencyBinding> dependencies = [];

    internal ComponentNode(
        ComponentGraph graph,
        int index,
        ComponentNode? parent,
        Identifier name,
        IReadOnlyList<IComponentPrototype> prototypes,
        IComponentSchema schema,
        IBlueprint? blueprint
    )
    {
        Graph = graph;
        Index = index;
        Parent = parent;
        Name = name;
        Prototypes = prototypes;
        Schema = schema;
        Blueprint = blueprint;
    }

    /// <summary>
    /// The graph this node belongs to.
    /// </summary>
    public ComponentGraph Graph { get; }

    /// <summary>
    /// The index of this node in <see cref="ComponentGraph.Nodes"/>; parents always precede their children.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// The address of this node in its graph.
    /// </summary>
    public GraphAddress Address => new(Graph, Index);

    /// <summary>
    /// The name of this node: the child component slot name (component type and optional given name) for children,
    /// or the entity prototype's name for the root.
    /// </summary>
    public Identifier Name { get; }

    /// <summary>
    /// The given name of this component, if it is a child which has one.
    /// </summary>
    public string? GivenName =>
        !IsRoot && ComponentsConfig.TryParseComponentName(Name, out _, out var givenName) ? givenName : null;

    /// <summary>
    /// Whether this node is the root (entity) of its graph.
    /// </summary>
    public bool IsRoot => Parent is null;

    /// <summary>
    /// The concrete component type of this node.
    /// </summary>
    public Type ComponentType => Prototype.SubjectType;

    /// <summary>
    /// The prototypes which apply to this node, from the oldest to the most derived.
    /// </summary>
    /// <remarks>
    /// For the root, the entity prototype's inheritance chain. For a child, the prototypes attached for it by each of
    /// its parent's layers (e.g. a base entity's child, then the derived entity's); each of those also applies its own
    /// base prototypes, which are not listed.
    /// </remarks>
    public IReadOnlyList<IComponentPrototype> Prototypes { get; }

    /// <summary>
    /// The most derived prototype of this node.
    /// </summary>
    public IComponentPrototype Prototype => Prototypes[^1];

    /// <summary>
    /// The compiled blueprint of this component, built from its <see cref="Prototypes"/> nested within the entity's
    /// build; <see langword="null"/> for the root, whose blueprint is the entity's own.
    /// </summary>
    public IBlueprint? Blueprint { get; }

    /// <summary>
    /// The schema of <see cref="ComponentType"/>.
    /// </summary>
    public IComponentSchema Schema { get; }

    /// <summary>
    /// The parent of this node, or <see langword="null"/> for the root.
    /// </summary>
    public ComponentNode? Parent { get; }

    /// <summary>
    /// The children of this node, ordered by name.
    /// </summary>
    public IReadOnlyList<ComponentNode> Children
    {
        get => children;
        internal set => children = value;
    }

    /// <summary>
    /// The dependencies of this node's component, in schema order, with the nodes they resolved to.
    /// </summary>
    public IReadOnlyList<ComponentDependencyBinding> Dependencies
    {
        get => dependencies;
        internal set => dependencies = value;
    }

    /// <summary>
    /// A readable path to this node from the root, for diagnostics, such as <c>wolf/Mover/Transform:head</c>.
    /// </summary>
    public string Path =>
        IsRoot
            ? Name.TryStringify(out var rootName)
                ? rootName
                : Name.ToString()
            : $"{Parent!.Path}/{DisplayName}";

    private string DisplayName => GivenName is { } givenName ? $"{ComponentType.Name}:{givenName}" : ComponentType.Name;

    /// <inheritdoc/>
    public override string ToString() => $"ComponentNode({Path})";
}

/// <summary>
/// A dependency of a component, as resolved in its <see cref="ComponentGraph"/>.
/// </summary>
/// <param name="Dependency">The dependency declared by the component's schema.</param>
/// <param name="Target">
/// The node which satisfies the dependency, or <see langword="null"/> if an optional dependency was not satisfied.
/// </param>
public sealed record ComponentDependencyBinding(IComponentDependency Dependency, ComponentNode? Target)
{
    /// <summary>
    /// Whether the dependency was satisfied.
    /// </summary>
    public bool IsResolved => Target is not null;
}
