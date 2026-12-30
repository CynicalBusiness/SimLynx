using System;
using System.Collections.Generic;
using System.Linq;
using Autofac;
using SimLynx.Core;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Prototyping;
using SimLynx.Simulation.ComponentModel.Schema;

namespace SimLynx.Simulation.ComponentModel.Graphs;

/// <summary>
/// Compiles the <see cref="ComponentGraph"/> of an entity from its <see cref="ComponentGraphDraft"/>, when the entity's
/// blueprint is built.
/// </summary>
/// <remarks>
/// <para>Compilation happens in passes over the complete tree, as dependencies may target any node:</para>
/// <list type="number">
/// <item>
/// Assemble the tree top-down. Each child component is compiled as a build nested within its parent's (its earlier
/// layers applying as base layers of its most derived one); its components configs contribute its own children to the
/// draft as they apply.
/// </item>
/// <item>Resolve each node's schema dependencies against the complete tree.</item>
/// <item>Order the nodes by their resolved dependencies, rejecting cycles.</item>
/// </list>
/// <para>
/// Every error is collected, and reported together in a single <see cref="ComponentGraphException"/>.
/// </para>
/// <para>
/// Not yet supported: just-in-time (implicit) dependencies, which would synthesize a missing component where the
/// dependency's selector allows it. Until then, non-<see cref="DependencyResolutionModes.Explicit"/> dependencies
/// behave as if explicit.
/// </para>
/// </remarks>
internal sealed class ComponentGraphCompiler
{
    private readonly ComponentGraphDraft draft;
    private readonly IBlueprintBuilder builder;
    private readonly IComponentSchemaResolver schemas;
    private readonly ComponentGraph graph;
    private readonly List<ComponentNode> nodes = [];
    private readonly List<string> errors = [];
    private Exception? firstException;

    private ComponentGraphCompiler(ComponentGraphDraft draft, IBlueprintBuilder builder, IComponentPrototype root)
    {
        this.draft = draft;
        this.builder = builder;
        schemas = builder.Container.Resolve<IComponentSchemaResolver>();
        graph = new ComponentGraph(root);
    }

    /// <summary>
    /// Compiles the component graph of the entity whose blueprint the given <paramref name="builder"/> is building.
    /// </summary>
    /// <param name="draft">The entity's component graph draft.</param>
    /// <param name="builder">The builder of the entity's blueprint.</param>
    /// <returns>The compiled graph.</returns>
    /// <exception cref="ComponentGraphException">If the graph is invalid.</exception>
    public static ComponentGraph Compile(ComponentGraphDraft draft, IBlueprintBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(draft, nameof(draft));
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        if (builder.Prototype is not IComponentPrototype root)
        {
            throw new ArgumentException($"{builder.Prototype} is not a component prototype.", nameof(builder));
        }

        return new ComponentGraphCompiler(draft, builder, root).Compile();
    }

    private ComponentGraph Compile()
    {
        var root = graph.Prototype;

        // the compiled prototype contributes last (after its replayed bases), but ensure it is the root's final layer
        var rootLayers = draft.Root.Layers.Where(layer => layer != root).Append(root).ToList();
        var rootLevel = builder.Context.TryGetValue<PrototypeContext>(out var level) ? level : null;
        BuildNode(parent: null, root.Name, rootLayers, draft.Root, rootLevel, blueprint: null);
        graph.Nodes = nodes;

        ResolveDependencies();
        graph.DependencyOrder = OrderByDependencies();

        if (errors.Count > 0)
        {
            throw new ComponentGraphException(root, errors, firstException);
        }

        return graph;
    }

    /// <param name="parent">The parent node, or <see langword="null"/> for the root.</param>
    /// <param name="name">The slot name of the node (the prototype name for the root).</param>
    /// <param name="layers">The prototypes which apply to the node, oldest first.</param>
    /// <param name="nodeDraft">The node's draft, holding the children contributed by its build.</param>
    /// <param name="level">The node's build level, which its children's builds are nested within.</param>
    /// <param name="blueprint">The node's compiled blueprint, or <see langword="null"/> for the root.</param>
    private ComponentNode BuildNode(
        ComponentNode? parent,
        Identifier name,
        IReadOnlyList<IComponentPrototype> layers,
        ComponentNodeDraft nodeDraft,
        PrototypeContext? level,
        IBlueprint? blueprint
    )
    {
        var prototype = layers[^1];

        IComponentSchema schema;
        ComponentSchemaException? schemaException = null;
        try
        {
            schema = schemas.GetSchema(prototype.SubjectType);
        }
        catch (ComponentSchemaException ex)
        {
            schemaException = ex;
            schema = new InvalidComponentSchema(prototype.SubjectType);
        }

        var node = new ComponentNode(graph, nodes.Count, parent, name, layers, schema, blueprint);
        nodes.Add(node);

        if (schemaException is not null)
        {
            AddError($"{node.Path}: {schemaException.Message}", schemaException);
        }

        if (!node.IsRoot && prototype.IsAbstract)
        {
            AddError($"{node.Path}: component {node.ComponentType} is abstract and cannot be part of an entity.");
        }

        // if the node's build failed (already reported), its children are unknown or incomplete, so none are built
        var children = new List<ComponentNode>();
        if (level is not null)
        {
            foreach (var (childName, childLayers) in nodeDraft.GetChildren())
            {
                children.Add(BuildChild(node, level, childName, childLayers));
            }
        }

        node.Children = children;
        return node;
    }

    /// <summary>
    /// Compiles a child component as a build nested within its parent's (contributing its own children to the draft),
    /// then builds its node.
    /// </summary>
    private ComponentNode BuildChild(
        ComponentNode parent,
        PrototypeContext? parentLevel,
        Identifier name,
        IReadOnlyList<IComponentPrototype> layers
    )
    {
        var nodeDraft = new ComponentNodeDraft();
        IBlueprint? blueprint = null;
        PrototypeContext? level = null;
        PrototypeCompilationException? compileException = null;

        // a parent whose build failed has no level, and no children are built for it (see BuildNode)
        if (parentLevel is not null)
        {
            var prototype = layers[^1];
            draft.RegisterChild(parentLevel, prototype, nodeDraft);
            try
            {
                // the layers before the most derived apply as its base layers
                blueprint = prototype.Compile(
                    new BlueprintCompileRequest(builder.Container)
                    {
                        Owner = parentLevel,
                        BaseLayers = [.. layers.Take(layers.Count - 1)],
                    }
                );
                level = blueprint.Context.TryGetValue<PrototypeContext>(out var nestedLevel) ? nestedLevel : null;
            }
            catch (PrototypeCompilationException ex)
            {
                compileException = ex;
            }
        }

        var node = BuildNode(parent, name, layers, nodeDraft, level, blueprint);
        if (compileException is not null)
        {
            AddError($"{node.Path}: {compileException.Message}", compileException);
        }

        return node;
    }

    private void ResolveDependencies()
    {
        foreach (var node in nodes)
        {
            node.Dependencies = [.. node.Schema.Dependencies.Select(dependency => Resolve(node, dependency))];
        }
    }

    private ComponentDependencyBinding Resolve(ComponentNode node, IComponentDependency dependency)
    {
        var exact = (dependency.ResolutionMode & DependencyResolutionModes.Exact) != 0;

        // the first selector with any candidates decides the dependency
        foreach (var selector in dependency.Selectors)
        {
            var matches = selector
                .Select(node.Address)
                .Select(address => graph[address])
                .Where(candidate =>
                    candidate != node
                    && (
                        exact
                            ? candidate.ComponentType == dependency.DependencyType
                            : dependency.DependencyType.IsAssignableFrom(candidate.ComponentType)
                    )
                )
                .Distinct()
                .ToList();

            switch (matches.Count)
            {
                case 0:
                    continue;
                case 1:
                    return new(dependency, matches[0]);
                default:
                    AddError(
                        $"{node.Path}: dependency '{dependency.Name}' on {dependency.DependencyType} is ambiguous "
                            + $"({selector.GetType().Name}): {string.Join(", ", matches.Select(m => m.Path))}."
                    );
                    return new(dependency, null);
            }
        }

        if ((dependency.ResolutionMode & DependencyResolutionModes.Required) != 0)
        {
            AddError(
                $"{node.Path}: required dependency '{dependency.Name}' on {dependency.DependencyType} is not satisfied "
                    + $"(searched: {string.Join(", ", dependency.Selectors.Select(s => s.GetType().Name))})."
            );
        }

        return new(dependency, null);
    }

    private List<ComponentNode> OrderByDependencies()
    {
        // depth-first from each node in tree pre-order; post-order places every node after its dependencies
        var states = new VisitState[nodes.Count]; // all Unvisited
        var path = new List<ComponentNode>();
        var order = new List<ComponentNode>(nodes.Count);

        foreach (var node in nodes)
        {
            Visit(node);
        }

        return order;

        void Visit(ComponentNode node)
        {
            switch (states[node.Index])
            {
                case VisitState.Visited:
                    return;
                case VisitState.Visiting:
                    var cycle = path.Skip(path.IndexOf(node)).Append(node).Select(n => n.Path);
                    AddError($"Dependency cycle: {string.Join(" -> ", cycle)}.");
                    return;
            }

            states[node.Index] = VisitState.Visiting;
            path.Add(node);
            foreach (var binding in node.Dependencies)
            {
                if (binding.Target is { } target)
                {
                    Visit(target);
                }
            }

            path.RemoveAt(path.Count - 1);
            states[node.Index] = VisitState.Visited;
            order.Add(node);
        }
    }

    private enum VisitState
    {
        Unvisited,
        Visiting,
        Visited,
    }

    private void AddError(string error, Exception? exception = null)
    {
        errors.Add(error);
        firstException ??= exception;
    }

    /// <summary>
    /// Placeholder schema for a node whose schema failed to compile, so compilation can continue and report every
    /// error; the graph is never published.
    /// </summary>
    private sealed class InvalidComponentSchema(Type componentType) : IComponentSchema
    {
        public Type ComponentType { get; } = componentType;

        public IReadOnlyList<IComponentStateSchema> States => [];

        public IReadOnlyList<IComponentDependency> Dependencies => [];
    }
}
