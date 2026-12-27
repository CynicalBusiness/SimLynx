using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Graph selector that selects all ancestors of a node in a <see cref="ITreeGraph"/>, if any exist.
/// </summary>
public sealed class AncestorsSelector : IGraphSelector
{
    /// <summary>
    /// Singleton instance of this selector.
    /// </summary>
    public static AncestorsSelector Instance { get; } = new();

    private AncestorsSelector() { }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> Select(GraphAddress origin)
    {
        if (origin.Graph is not ITreeGraph treeGraph)
        {
            return [];
        }

        return treeGraph.GetAncestors(origin);
    }
}
