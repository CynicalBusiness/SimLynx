using System;
using System.Collections.Generic;
using SimLynx.Core.NodeGraphs;
using SimLynx.Simulation.ComponentModel.Graphs;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// The components of one spawned entity, one per node of its <see cref="ComponentGraph"/>.
/// </summary>
/// <remarks>
/// A tree is assembled when its entity is spawned: every component is constructed (top-down), then every component
/// reference is bound, then every component is initialized (bottom-up), and finally the tree is published. If any step
/// fails, the whole tree is discarded. Once published, the tree is immutable.
/// </remarks>
public sealed class ComponentTree
{
    private readonly Component[] components; // elements are null until constructed
    private bool isConstructed;

    internal ComponentTree(ComponentGraph graph)
    {
        Graph = graph;
        components = new Component[graph.Nodes.Count];
    }

    /// <summary>
    /// The compiled graph this tree was assembled from.
    /// </summary>
    public ComponentGraph Graph { get; }

    /// <summary>
    /// Whether the tree has been fully assembled and published.
    /// </summary>
    public bool IsPublished { get; private set; }

    /// <summary>
    /// The root component of the tree.
    /// </summary>
    public Entity Entity => (Entity)this[Graph.Root];

    /// <summary>
    /// Every component of the tree, indexed like <see cref="ComponentGraph.Nodes"/> (tree pre-order).
    /// </summary>
    /// <exception cref="InvalidOperationException">If the tree's components have not all been constructed yet.</exception>
    public IReadOnlyList<Component> Components =>
        isConstructed
            ? components
            : throw new InvalidOperationException("The components of the tree have not all been constructed yet.");

    /// <summary>
    /// Gets the component of the given <paramref name="node"/>.
    /// </summary>
    /// <exception cref="ArgumentException">If the node belongs to a different graph.</exception>
    /// <exception cref="InvalidOperationException">If the component has not been constructed yet.</exception>
    public Component this[ComponentNode node]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(node, nameof(node));
            if (!ReferenceEquals(node.Graph, Graph))
            {
                throw new ArgumentException($"{node} does not belong to {Graph}.", nameof(node));
            }

            return components[node.Index]
                ?? throw new InvalidOperationException($"The component of {node} has not been constructed yet.");
        }
    }

    /// <summary>
    /// Gets the component at the given <paramref name="address"/> of <see cref="Graph"/>.
    /// </summary>
    public Component this[GraphAddress address] => this[Graph[address]];

    internal bool IsSet(ComponentNode node) => components[node.Index] is not null;

    internal void Set(ComponentNode node, Component component) => components[node.Index] = component;

    internal void MarkConstructed() => isConstructed = true;

    internal void Publish() => IsPublished = true;

    /// <inheritdoc/>
    public override string ToString() => $"ComponentTree({Graph.Prototype.Name})";
}
