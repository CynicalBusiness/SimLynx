using System.Collections.Generic;
using System.Linq;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// Extensions related to node graphs.
/// </summary>
public static class GraphExtensions
{
    extension(ITreeGraph @this)
    {
        /// <summary>
        /// Enumerates all ancestors of the node at the given <paramref name="origin"/> address, starting from the
        /// parent and working up the tree to the root. If the node is the root, returns an empty enumeration.
        /// </summary>
        /// <param name="origin">The address of the node whose ancestors are to be retrieved.</param>
        /// <returns>An enumeration of addresses of the ancestors of the node.</returns>
        public IEnumerable<GraphAddress> GetAncestors(GraphAddress origin)
        {
            var parent = origin;
            while (@this.TryGetParent(parent, out parent))
            {
                yield return parent;
            }
        }
    }

    extension<T>(GraphAddress<T> @this)
        where T : notnull, IGraph
    {
        /// <summary>
        /// Gets the origin address of the graph that this address is associated with.
        /// </summary>
        public GraphAddress<T> Origin => @this.Graph.Origin.As<T>();

        /// <summary>
        /// Gets an enumeration of addresses of nodes that are connected to this address in the graph.
        /// </summary>
        public IEnumerable<GraphAddress<T>> GetConnected() =>
            @this.Graph.GetConnected(@this).Select(address => address.As<T>());
    }

    extension<T>(GraphAddress<T> @this)
        where T : notnull, ITreeGraph
    {
        /// <summary>
        /// The root address of the tree graph that this address is associated with.
        /// </summary>
        /// <remarks>
        /// Alias of <see cref="get_Origin{T}(GraphAddress{T})"/>.
        /// </remarks>
        public GraphAddress<T> Root => @this.Origin;

        /// <summary>
        /// The parent of the node at this address, or null if this address is the root of the tree.
        /// </summary>
        public GraphAddress<T>? Parent => @this.Graph.TryGetParent(@this, out var parent) ? parent.As<T>() : null;

        /// <summary>
        /// Tries to get the parent of the node at this address, returning <see langword="true"/> if the parent exists,
        /// or <see langword="false"/> if this address is the root of the tree.
        /// </summary>
        /// <param name="parent">The parent of the node if it exists; otherwise, the default value.</param>
        /// <returns>True if the parent exists; otherwise, false.</returns>
        public bool TryGetParent(out GraphAddress<T> parent)
        {
            if (@this.Graph.TryGetParent(@this, out var p))
            {
                parent = p.As<T>();
                return true;
            }

            parent = default!;
            return false;
        }

        /// <summary>
        /// Enumerates all children of the node at this address.
        /// </summary>
        /// <remarks>
        /// Alias of <see cref="GetConnected{T}(GraphAddress{T})"/>.
        /// </remarks>
        /// <returns>An enumeration of addresses of the children of the node.</returns>
        public IEnumerable<GraphAddress<T>> GetChildren() => @this.GetConnected();
    }
}
