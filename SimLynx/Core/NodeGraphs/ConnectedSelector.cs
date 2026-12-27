using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Graph selector which always selects the results of <see cref="IGraph.GetConnected"/> for the given origin address.
/// </summary>
public sealed class ConnectedSelector : IGraphJITSelector
{
    /// <summary>
    /// Singleton instance of this selector.
    /// </summary>
    public static ConnectedSelector Instance { get; } = new();

    private ConnectedSelector() { }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> Select(GraphAddress origin)
    {
        return origin.Graph.GetConnected(origin);
    }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> SelectJITEdges(GraphAddress origin)
    {
        return [origin];
    }
}
