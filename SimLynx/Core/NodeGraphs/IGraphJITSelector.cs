using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// A type of graph selector that can provide edges for just-in-time (JIT) nodes.
/// </summary>
/// <remarks>
/// While graphs are immutable, JIT nodes can be synthesized on-demand by some graph implementations. Some graph
/// builders, too, may use this information to create nodes/edges implicitly, such as implicit dependencies.
/// </remarks>
public interface IGraphJITSelector : IGraphSelector
{
    /// <summary>
    /// Selects address(es) that new JIT nodes should connect to, if any, as requested by the <paramref name="origin"/>
    /// node.
    /// </summary>
    /// <param name="origin">The origin node from which to select JIT edges.</param>
    /// <returns>An enumeration of graph addresses that new JIT nodes should connect to.</returns>
    public IEnumerable<GraphAddress> SelectJITEdges(GraphAddress origin);
}
