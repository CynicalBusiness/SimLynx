using System.Collections.Generic;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Graph selector that selects only the parent of a node, if it exists.
/// </summary>
/// <remarks>
/// If the graph is not a <see cref="ITreeGraph"/>, this selector will always return an empty enumeration.
/// </remarks>
public sealed class ParentSelector : IGraphSelector
{
    /// <summary>
    /// Singleton instance of this selector.
    /// </summary>
    public static ParentSelector Instance { get; } = new();

    private ParentSelector() { }

    /// <inheritdoc/>
    public IEnumerable<GraphAddress> Select(GraphAddress origin)
    {
        return origin.Graph is ITreeGraph treeGraph && treeGraph.TryGetParent(origin, out var parent) ? [parent] : [];
    }
}
