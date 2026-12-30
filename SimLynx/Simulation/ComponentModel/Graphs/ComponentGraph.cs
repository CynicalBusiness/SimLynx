using System;
using System.Collections.Generic;
using System.Linq;
using SimLynx.Core.NodeGraphs;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Graphs;

/// <summary>
/// The compiled, immutable component tree of an entity prototype.
/// </summary>
/// <remarks>
/// <para>
/// Compiled when an entity prototype compiles, and stored in its blueprint's context. Every node is a component whose
/// configuration, schema, and dependencies are fully resolved.
/// </para>
/// <para>
/// The tree is strictly 1:1 with its root: every node has exactly one component per entity instance.
/// </para>
/// </remarks>
public sealed class ComponentGraph : ITreeGraph<ComponentNode>, IBlueprintContext
{
    private IReadOnlyList<ComponentNode> nodes = [];
    private IReadOnlyList<ComponentNode> dependencyOrder = [];

    internal ComponentGraph(IComponentPrototype prototype)
    {
        Prototype = prototype;
    }

    /// <summary>
    /// The entity prototype this graph was compiled from.
    /// </summary>
    public IComponentPrototype Prototype { get; }

    /// <summary>
    /// The root (entity) node.
    /// </summary>
    public ComponentNode Root => nodes[0];

    /// <summary>
    /// Every node, in tree pre-order: parents always precede their children, and siblings are ordered by name.
    /// </summary>
    public IReadOnlyList<ComponentNode> Nodes
    {
        get => nodes;
        internal set => nodes = value;
    }

    /// <summary>
    /// Every node, ordered so that each node follows the nodes its dependencies resolved to.
    /// </summary>
    /// <remarks>
    /// The order is deterministic: a depth-first traversal of dependencies, starting from each node in tree pre-order.
    /// </remarks>
    public IReadOnlyList<ComponentNode> DependencyOrder
    {
        get => dependencyOrder;
        internal set => dependencyOrder = value;
    }

    /// <inheritdoc/>
    public GraphAddress Origin => new(this, 0);

    /// <inheritdoc/>
    public ComponentNode this[GraphAddress address]
    {
        get
        {
            address.ThrowIfForeign(this);
            return nodes[address.Value];
        }
    }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> GetAll() => nodes.Select(node => node.Address);

    /// <inheritdoc/>
    public bool TryGetParent(GraphAddress origin, out GraphAddress parent)
    {
        if (this[origin].Parent is { } parentNode)
        {
            parent = parentNode.Address;
            return true;
        }

        parent = GraphAddress.Invalid;
        return false;
    }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> GetChildren(GraphAddress origin) =>
        this[origin].Children.Select(child => child.Address);

    /// <inheritdoc/>
    public override string ToString() => $"ComponentGraph({Prototype.Name})";
}
