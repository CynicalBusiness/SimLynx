using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Selector for nodes in a graph
/// </summary>
public interface IGraphSelector
{
    /// <summary>
    /// Selects nodes in the graph based on the given <paramref name="origin"/> address.
    /// </summary>
    /// <param name="origin">The address of the node from which selection starts.</param>
    /// <returns>An enumeration of addresses of the selected nodes.</returns>
    public IEnumerable<IGraphAddress> Select(IGraphAddress origin);
}
