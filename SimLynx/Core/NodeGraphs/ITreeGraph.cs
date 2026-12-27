using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Represents a hierarchical tree-shaped graph structure.
/// </summary>
public interface ITreeGraph : IGraph
{
    /// <summary>
    /// Attempts to get the parent of the node at the given <paramref name="origin"/> address. If the node is the root,
    /// returns false.
    /// </summary>
    /// <param name="origin">The address of the node whose parent is to be retrieved.</param>
    /// <param name="parent">The address of the parent node, if it exists.</param>
    /// <returns>True if the parent exists; false if the node is the root.</returns>
    public bool TryGetParent(GraphAddress origin, out GraphAddress parent);

    /// <summary>
    /// Gets an enumeration of addresses of the children of the node at the given <paramref name="origin"/> address.
    /// </summary>
    /// <param name="origin">The address of the node whose children are to be retrieved.</param>
    /// <returns>An enumeration of addresses of the children of the node.</returns>
    public IEnumerable<GraphAddress> GetChildren(GraphAddress origin);

    IEnumerable<GraphAddress> IGraph.GetConnected(GraphAddress origin) => GetChildren(origin);
}

/// <summary>
/// Represents a hierarchical tree-shaped graph structure of <typeparamref name="TNode"/> nodes.
/// </summary>
/// <typeparam name="TNode">The type of node in the graph</typeparam>
public interface ITreeGraph<TNode> : ITreeGraph, IGraph<TNode> { }
