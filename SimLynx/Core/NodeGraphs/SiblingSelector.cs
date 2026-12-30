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
        // a new sibling is attached to the origin's parent; the root has no parent, so it can have no siblings
        return origin.Graph is ITreeGraph treeGraph && treeGraph.TryGetParent(origin, out var parent) ? [parent] : [];
    }
}
