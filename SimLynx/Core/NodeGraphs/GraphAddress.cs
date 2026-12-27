using System;

namespace SimLynx.Core.NodeGraphs;

/// <summary>
/// The address of a node within a graph.
/// </summary>
/// <param name="Graph">The graph to which this address belongs.</param>
/// <param name="Value">The opaque value identifying the node within the graph.</param>
public readonly record struct GraphAddress(IGraph Graph, int Value)
{
    /// <summary>
    /// A graph address that is always invalid.
    /// </summary>
    public static readonly GraphAddress Invalid = default;

    /// <summary>
    /// Wraps this address in a strongly-typed <see cref="GraphAddress{TGraph}"/> for the given graph type.
    /// </summary>
    /// <typeparam name="TGraph"></typeparam>
    /// <returns></returns>
    public GraphAddress<TGraph> As<TGraph>()
        where TGraph : IGraph => new(this);

    /// <summary>
    /// Throws an <see cref="ArgumentException"/> if the given <paramref name="graph"/> is not the same graph that
    /// this address belongs to.
    /// </summary>
    /// <param name="graph">The graph to check against.</param>
    /// <exception cref="ArgumentException">If the given <paramref name="graph"/> is not the same graph.</exception>
    public void ThrowIfForeign(IGraph graph)
    {
        if (!ReferenceEquals(Graph, graph))
        {
            throw new ArgumentException($"Address {this} does not belong to graph {graph}.", nameof(graph));
        }
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"GraphAddress({Graph}@{Value})";
    }
}

/// <summary>
/// A typed address of a node within a graph.
/// </summary>
/// <remarks>
/// Serves as a strongly-typed wrapper around a <see cref="GraphAddress"/>.
/// </remarks>
/// <typeparam name="TGraph"></typeparam>
public readonly struct GraphAddress<TGraph>
    where TGraph : notnull, IGraph
{
    /// <summary>
    /// Creates a new typed graph address from the given <paramref name="address"/>.
    /// </summary>
    /// <param name="address">The address to wrap.</param>
    /// <exception cref="ArgumentException">If the underlying graph of the address is not a(n) <typeparamref name="TGraph"/>.</exception>
    public GraphAddress(GraphAddress address)
    {
        if (address.Graph is not TGraph)
        {
            throw new ArgumentException(
                $"Address {address} does not belong to graph type {typeof(TGraph).Name}.",
                nameof(address)
            );
        }

        Address = address;
    }

    /// <summary>
    /// Implicitly converts a <see cref="GraphAddress{TGraph}"/> to a <see cref="GraphAddress"/> from its
    /// <see cref="Address"/>.
    /// </summary>
    /// <param name="typedAddress"></param>
    public static implicit operator GraphAddress(GraphAddress<TGraph> typedAddress) => typedAddress.Address;

    /// <summary>
    /// Implicitly converts a <see cref="GraphAddress"/> to a <see cref="GraphAddress{TGraph}"/> if the underlying
    /// graph is of the correct type.
    /// </summary>
    /// <param name="address">The address to convert.</param>
    /// <exception cref="ArgumentException">If the underlying graph of the address is not a(n) <typeparamref name="TGraph"/>.</exception>
    public static implicit operator GraphAddress<TGraph>(GraphAddress address) => new(address);

    /// <summary>
    /// The underlying graph address that this typed address wraps.
    /// </summary>
    public GraphAddress Address { get; }

    /// <inheritdoc cref="GraphAddress.Graph"/>
    public TGraph Graph => (TGraph)Address.Graph;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is GraphAddress<TGraph> other && Equals(other);
    }

    /// <inheritdoc cref="Equals(object?)"/>
    public bool Equals(GraphAddress<TGraph> other)
    {
        return Address.Equals(other.Address);
    }

    /// <inheritdoc cref="Equals(object?)"/>
    public bool Equals(GraphAddress other)
    {
        return Address.Equals(other);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return Address.GetHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"GraphAddress<{typeof(TGraph).Name}>({Address})";
    }
}
