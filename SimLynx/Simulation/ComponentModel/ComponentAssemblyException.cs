using System;
using SimLynx.Simulation.ComponentModel.Graphs;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Exception thrown when the component tree of an entity being spawned cannot be assembled.
/// </summary>
/// <remarks>
/// The incomplete tree is discarded: components constructed so far which are <see cref="IDisposable"/> are disposed.
/// </remarks>
public class ComponentAssemblyException : Exception
{
    /// <summary>
    /// Creates a new exception for a failure at the given <paramref name="node"/>.
    /// </summary>
    /// <param name="node">The node whose component failed.</param>
    /// <param name="stage">The assembly stage which failed (e.g. construction).</param>
    /// <param name="innerException">The exception which caused the failure.</param>
    public ComponentAssemblyException(ComponentNode node, string stage, Exception innerException)
        : base(
            $"Failed to assemble {node.Graph.Prototype}: {stage} of {node.Path} failed: {innerException.Message}",
            innerException
        )
    {
        Node = node;
        Stage = stage;
    }

    /// <summary>
    /// The node whose component failed.
    /// </summary>
    public ComponentNode Node { get; }

    /// <summary>
    /// The assembly stage which failed.
    /// </summary>
    public string Stage { get; }
}
