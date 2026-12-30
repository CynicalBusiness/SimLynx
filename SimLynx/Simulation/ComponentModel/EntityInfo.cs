using System;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Static contextual information about an <see cref="Entity"/> component in an entity tree.
/// </summary>
public class EntityInfo : ComponentInfo
{
    // TODO stub: validate that componentType is an Entity type once entity trees are implemented
    internal EntityInfo(GraphAddress address, Type componentType)
        : base(address, componentType) { }
}
