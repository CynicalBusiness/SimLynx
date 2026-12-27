using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// An immutable graph structure.
/// </summary>
public interface IGraph
{
    /// <summary>
    /// The "origin" address of this graph, from which all other addresses in the graph originate.
    /// </summary>
    public GraphAddress Origin { get; }

    /// <summary>
    /// Gets an enumeration of all addresses of nodes in this graph.
    /// </summary>
    /// <remarks>
    /// The exact order of the addresses is up to the implementation of the graph, but should remain consistent
    /// between calls on the same instance.
    /// </remarks>
    /// <returns>The enumeration of all addresses.</returns>
    public IEnumerable<GraphAddress> GetAll();

    /// <summary>
    /// Gets an enumeration of all addresses of nodes that are connected to the given <paramref name="origin"/>.
    /// </summary>
    /// <remarks>
    /// Depending on the implementation of the graph, these edges may be undirected and getting the edges any results
    /// from this method may cycle and result in the <paramref name="origin"/> being returned as one of the connected
    /// nodes.
    /// <br/>
    /// Even if edges are directed, some implementations may allow cycles anyway (i.e. <c>A -> B -> C -> A</c>).
    /// </remarks>
    /// <param name="origin">The address of the node whose connected nodes are to be retrieved.</param>
    /// <returns>An enumeration of addresses of nodes connected to the given <paramref name="origin"/>.</returns>
    public IEnumerable<GraphAddress> GetConnected(GraphAddress origin);
}

/// <summary>
/// An immutable graph structure of <typeparamref name="TNode"/> nodes.
/// </summary>
/// <typeparam name="TNode">The type of node in the graph.</typeparam>
public interface IGraph<out TNode> : IGraph
{
    /// <summary>
    /// Resolves the node at the given <paramref name="address"/> in this graph.
    /// </summary>
    /// <param name="address">The address of the node to be resolved.</param>
    /// <returns>The node at the given address.</returns>
    public TNode this[GraphAddress address] { get; }
}
