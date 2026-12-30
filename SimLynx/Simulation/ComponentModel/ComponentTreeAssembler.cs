using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autofac;
using Autofac.Core;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Graphs;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Assembles the <see cref="ComponentTree"/> of an entity as it is created from its blueprint.
/// </summary>
/// <remarks>
/// <para>Hooked into every entity blueprint (see <see cref="ComponentGraphConfig{TEntity}"/>):</para>
/// <list type="number">
/// <item>Before the entity is created, a context is allocated for every node, and the root's is given to the entity.</item>
/// <item>
/// After the entity is created, every other component is constructed top-down from its node's blueprint; then every
/// resolved component reference is bound; then every component is initialized bottom-up; then the tree is published.
/// </item>
/// </list>
/// <para>
/// Any failure discards the incomplete tree (disposing the components constructed so far) and throws a
/// <see cref="ComponentAssemblyException"/>.
/// </para>
/// </remarks>
internal static class ComponentTreeAssembler
{
    /// <summary>
    /// Begins assembling the tree of the entity about to be created with the given <paramref name="config"/>.
    /// </summary>
    public static void Begin(IBlueprintInstanceConfig config)
    {
        if (!config.Context.TryGetValue<ComponentGraph>(out var graph))
        {
            throw new InvalidOperationException("Cannot create an entity whose blueprint has no component graph.");
        }

        var assembly = new Assembly(graph);
        config.Context.Set(assembly);
        config.AddParameters(ContextParameter(assembly.Contexts[0]));
    }

    /// <summary>
    /// Completes assembling the tree of the newly created <paramref name="entity"/>.
    /// </summary>
    public static void Complete(IBlueprintInstanceConfig config, Entity entity)
    {
        if (!config.Context.TryGetValue<Assembly>(out var assembly))
        {
            throw new InvalidOperationException($"The assembly of {entity}'s component tree was not begun.");
        }

        config.Context.Remove<Assembly>();

        var tree = assembly.Tree;
        var graph = tree.Graph;
        var node = graph.Root;
        var stage = "construction";
        try
        {
            tree.Set(node, entity);

            // top-down: parents before children (tree pre-order)
            foreach (var child in graph.Nodes.Skip(1))
            {
                node = child;
                tree.Set(child, Construct(child, assembly.Contexts[child.Index], config.Container));
            }

            tree.MarkConstructed();

            stage = "binding";
            foreach (var bound in graph.Nodes)
            {
                node = bound;
                Bind(tree, bound);
            }

            // bottom-up: children before parents (reverse tree pre-order)
            stage = "initialization";
            foreach (var initialized in graph.Nodes.Reverse())
            {
                node = initialized;
                tree[initialized].Initialize();
            }

            tree.Publish();
        }
        catch (Exception ex)
        {
            Discard(tree);
            throw new ComponentAssemblyException(node, stage, ex);
        }
    }

    private static Component Construct(ComponentNode node, ComponentContext context, IComponentContext container)
    {
        // blueprints are covariant in their subject, so a child's blueprint is a blueprint of a component
        if (node.Blueprint is not IBlueprint<Component> blueprint)
        {
            throw new InvalidOperationException($"{node} has no component blueprint.");
        }

        var component = blueprint.CreateInstance(
            new BlueprintCreateRequest<Component>(container)
            {
                PreCreateHandlers = [config => config.AddParameters(ContextParameter(context))],
            }
        );

        if (!node.ComponentType.IsInstanceOfType(component))
        {
            throw new InvalidOperationException(
                $"The blueprint of {node} created a {component.GetType()}, not a {node.ComponentType}."
            );
        }

        return component;
    }

    private static void Bind(ComponentTree tree, ComponentNode node)
    {
        var component = tree[node];
        foreach (var binding in node.Dependencies)
        {
            if (binding.Target is not { } target)
            {
                continue; // unsatisfied optional dependency: left unbound
            }

            // the schema only accepts ComponentRef<T> instance fields of the component's own type hierarchy
            var field = (FieldInfo)binding.Dependency.Source;
            var reference = Activator.CreateInstance(
                field.FieldType,
                BindingFlags.Instance | BindingFlags.NonPublic,
                binder: null,
                args: [tree[target]],
                culture: null
            );
            field.SetValue(component, reference);
        }
    }

    private static IEnumerable<Parameter> ContextParameter(ComponentContext context) =>
        [TypedParameter.From<IComponentContextInfo>(context)];

    private static void Discard(ComponentTree tree)
    {
        foreach (var node in tree.Graph.Nodes.Reverse())
        {
            if (tree.IsSet(node) && tree[node] is IDisposable disposable)
            {
                try
                {
                    disposable.Dispose();
                }
                catch
                {
                    // the assembly failure is what gets reported
                }
            }
        }
    }

    /// <summary>
    /// The state of a tree being assembled, kept in the entity's instance config between creation handlers.
    /// </summary>
    private sealed class Assembly : IBlueprintContext
    {
        public Assembly(ComponentGraph graph)
        {
            Tree = new ComponentTree(graph);
            Contexts = [.. graph.Nodes.Select(node => new ComponentContext(node, Tree))];
        }

        public ComponentTree Tree { get; }

        public ComponentContext[] Contexts { get; }
    }
}

/// <summary>
/// The context of a component within its entity's component tree.
/// </summary>
internal sealed class ComponentContext(ComponentNode node, ComponentTree tree) : IComponentContextInfo
{
    public IComponentPrototype Prototype => Node.Prototype;

    public Identifier Name => Node.Name;

    public ComponentNode Node { get; } = node;

    public ComponentTree Tree { get; } = tree;

    public override string ToString() => $"ComponentContext({Node.Path})";
}
