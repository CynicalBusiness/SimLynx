using System;
using System.Collections.Generic;
using System.Linq;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Graphs;

/// <summary>
/// The <see cref="ComponentGraph"/> of an entity while its blueprint is being built.
/// </summary>
/// <remarks>
/// <para>
/// Lives in the entity build's (top-level) context. Entity graph configs (including those replayed from base entities)
/// contribute the root's layers, and components configs contribute the children of the node their build is for:
/// directly for the root, and for nested child builds by reaching up to this draft through
/// <see cref="PrototypeContext.Root"/>.
/// </para>
/// <para>
/// Built into the final <see cref="ComponentGraph"/> when the entity's blueprint is built, which in turn compiles each
/// child component as a nested build (see <see cref="ComponentGraphCompiler"/>).
/// </para>
/// </remarks>
internal sealed class ComponentGraphDraft : IBlueprintContextDraft
{
    private readonly List<(PrototypeContext Owner, IPrototype Prototype, ComponentNodeDraft Node)> children = [];

    /// <summary>
    /// The draft of the root (entity) node.
    /// </summary>
    public ComponentNodeDraft Root { get; } = new();

    /// <summary>
    /// Finds the graph draft of the entity build which the given <paramref name="builder"/> is (or is nested within).
    /// </summary>
    public static ComponentGraphDraft? Find(IBlueprintBuilder builder) =>
        builder.Context.TryGetValue<PrototypeContext>(out var level)
        && level.Root.Context.TryGetValue<ComponentGraphDraft>(out var draft)
            ? draft
            : null;

    /// <summary>
    /// Gets the draft of the node which the given <paramref name="builder"/> is building, if any: the root for the
    /// entity's own build, or the registered node of a nested child build.
    /// </summary>
    public ComponentNodeDraft? GetNode(IBlueprintBuilder builder)
    {
        if (!builder.Context.TryGetValue<PrototypeContext>(out var level))
        {
            return null;
        }

        if (level.IsRoot)
        {
            return Root;
        }

        // a child's build is identified by the build it is nested within and the prototype it compiles, both of which
        // are kept by any updates to its prototype context
        foreach (var (owner, prototype, node) in children)
        {
            if (ReferenceEquals(owner, level.Owner) && ReferenceEquals(prototype, level.Prototype))
            {
                return node;
            }
        }

        return null;
    }

    /// <summary>
    /// Registers the upcoming build of a child node, compiling <paramref name="prototype"/> nested within
    /// <paramref name="owner"/>, so components configs applied to it contribute to the right node.
    /// </summary>
    public void RegisterChild(PrototypeContext owner, IPrototype prototype, ComponentNodeDraft node) =>
        children.Add((owner, prototype, node));

    /// <inheritdoc/>
    public IBlueprintContext Build(IBlueprintBuilder builder) => ComponentGraphCompiler.Compile(this, builder);
}

/// <summary>
/// The draft of one node of a <see cref="ComponentGraphDraft"/>.
/// </summary>
internal sealed class ComponentNodeDraft
{
    private readonly List<IComponentPrototype> layers = [];
    private readonly Dictionary<Identifier, List<IComponentPrototype>> children = [];

    /// <summary>
    /// The prototypes which apply to this node, oldest first.
    /// </summary>
    public IReadOnlyList<IComponentPrototype> Layers => layers;

    /// <summary>
    /// Adds a prototype which applies to this node, after those already added.
    /// </summary>
    public void AddLayer(IComponentPrototype prototype)
    {
        if (!layers.Contains(prototype))
        {
            layers.Add(prototype);
        }
    }

    /// <summary>
    /// Adds child components attached by one of this node's layers, after those attached by earlier layers.
    /// </summary>
    public void AddChildren(IEnumerable<IComponentPrototype> attached)
    {
        foreach (var child in attached)
        {
            if (!children.TryGetValue(child.Name, out var childLayers))
            {
                children[child.Name] = childLayers = [];
            }

            if (!childLayers.Contains(child))
            {
                childLayers.Add(child);
            }
        }
    }

    /// <summary>
    /// The merged children of this node, ordered by slot name, each with the layers which apply to it (oldest first).
    /// </summary>
    /// <remarks>
    /// A reset in a child's layer discards the layers before it.
    /// </remarks>
    public IEnumerable<(Identifier Name, IReadOnlyList<IComponentPrototype> Layers)> GetChildren() =>
        children
            .OrderBy(child => (string)child.Key.Specifier, StringComparer.Ordinal)
            .ThenBy(child => (string)child.Key.Qualifier, StringComparer.Ordinal)
            .Select(child =>
            {
                var lastReset = child.Value.FindLastIndex(prototype => prototype.Config.IsReset);
                IReadOnlyList<IComponentPrototype> childLayers =
                    lastReset > 0 ? child.Value.GetRange(lastReset, child.Value.Count - lastReset) : child.Value;
                return (child.Key, childLayers);
            });
}
