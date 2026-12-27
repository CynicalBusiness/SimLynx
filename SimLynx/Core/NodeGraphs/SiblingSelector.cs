using System.Collections.Generic;
using System.Linq;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Graph selector that selects the siblings of a node, if they exist.
/// </summary>
public sealed class SiblingSelector : IGraphJITSelector
{
    /// <summary>
    /// Singleton instance of this selector.
    /// </summary>
    public static SiblingSelector Instance { get; } = new();

    private SiblingSelector() { }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> Select(GraphAddress origin)
    {
        if (origin.Graph is not ITreeGraph treeGraph || !treeGraph.TryGetParent(origin, out var parent))
        {
            return [];
        }

        return treeGraph.GetChildren(parent).Where(child => child != origin);
    }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> SelectJITEdges(GraphAddress origin)
    {
        // the new parent is the origin itself when selecting JIT siblings.
        if (origin.Graph is not ITreeGraph treeGraph || !treeGraph.TryGetParent(origin, out var parent))
        {
            return [];
        }

        return treeGraph.GetChildren(parent).Where(child => child != origin);
    }
}
