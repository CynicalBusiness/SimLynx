using System;
using System.Linq;
using Autofac;
using SimLynx.Core.NodeGraphs;
using SimLynx.Design;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Design.Prototyping.Contexts;
using SimLynx.Design.Prototyping.Properties;
using SimLynx.Simulation.ComponentModel;
using SimLynx.Simulation.ComponentModel.Graphs;
using SimLynx.Simulation.ComponentModel.Prototyping;
using SimLynx.Simulation.ComponentModel.Schema;
using SimLynx.Testing;

namespace SimLynx.Tests.Simulation;

public class ComponentGraphs(ComponentGraphs.Fixture fixture) : IClassFixture<ComponentGraphs.Fixture>, IDisposable
{
    private ILifetimeScope Container => fixture.PhaseScope;

    private PrototypeRegistry<Entity> Registry =>
        (PrototypeRegistry<Entity>)Container.Resolve<IPrototypeRegistry<Entity>>();

    private PrototypeRegistry<Component> ComponentRegistry =>
        (PrototypeRegistry<Component>)Container.Resolve<IPrototypeRegistry<Component>>();

    public void Dispose()
    {
        Registry.Clear();
        ComponentRegistry.Clear();
    }

    [Fact]
    public void Entity_WithoutChildren_CompilesSingleNodeGraph()
    {
        var pawn = Configure<Pawn>("pawn");

        var graph = Compile(pawn);

        var root = Assert.Single(graph.Nodes);
        Assert.Same(graph.Root, root);
        Assert.Same(pawn, root.Prototype);
        Assert.Same(pawn, graph.Prototype);
        Assert.Equal(typeof(Pawn), root.ComponentType);
        Assert.Equal(typeof(Pawn), root.Schema.ComponentType);
        Assert.True(root.IsRoot);
        Assert.Equal("pawn", root.Path);
        Assert.Equal([root], graph.DependencyOrder);
    }

    [Fact]
    public void Children_FormTreeInPreOrder_OrderedByName()
    {
        var pawn = Configure<Pawn>("pawn");
        // given names distinguish siblings of the same type (brains have no ambiguous dependencies)
        pawn.Component<Brain>("left");
        pawn.Component<Brain>();
        pawn.Component<Transform>();
        pawn.Component<Mover>().Component<Wheel>();

        var graph = Compile(pawn);

        Assert.Equal(
            ["pawn", "pawn/Brain", "pawn/Brain:left", "pawn/Mover", "pawn/Mover/Wheel", "pawn/Transform"],
            graph.Nodes.Select(node => node.Path)
        );
        Assert.Equal(graph.Nodes.Select((_, i) => i), graph.Nodes.Select(node => node.Index));

        var mover = Node(graph, "pawn/Mover");
        var wheel = Node(graph, "pawn/Mover/Wheel");
        Assert.Same(graph.Root, mover.Parent);
        Assert.Equal([wheel], mover.Children);
        Assert.Equal(ComponentsConfig.GetComponentName<Mover>(), mover.Name);
        Assert.Null(mover.GivenName);
        Assert.Equal("left", Node(graph, "pawn/Brain:left").GivenName);

        // the graph is a tree graph over the same nodes, usable with graph selectors
        Assert.True(graph.TryGetParent(wheel.Address, out var wheelParent));
        Assert.Same(mover, graph[wheelParent]);
        Assert.False(graph.TryGetParent(graph.Origin, out _));
        Assert.Equal(
            ["pawn/Brain", "pawn/Brain:left", "pawn/Transform"],
            SiblingSelector.Instance.Select(mover.Address).Select(address => graph[address].Path)
        );
    }

    [Fact]
    public void Children_AreNotAttachedByLookupAlone()
    {
        var pawn = Configure<Pawn>("pawn");
        Assert.NotNull(pawn.Components[ComponentsConfig.GetComponentName<Transform>()]);

        Assert.Single(Compile(pawn).Nodes);
    }

    [Fact]
    public void Inheritance_MergesChildrenBySlotName()
    {
        var critter = Configure<Pawn>("critter", isAbstract: true);
        var critterTransform = critter.Component<Transform>();
        var wolf = Configure<Wolf>("wolf", baseId: "critter");
        var wolfTransform = wolf.Component<Transform>();
        wolf.Component<Mover>();

        var wolfGraph = Compile(wolf);
        var critterGraph = Compile(critter);

        Assert.Equal([critter, wolf], wolfGraph.Root.Prototypes);
        Assert.Equal(typeof(Wolf), wolfGraph.Root.ComponentType);
        Assert.Equal(["wolf", "wolf/Mover", "wolf/Transform"], wolfGraph.Nodes.Select(node => node.Path));
        Assert.Equal([critterTransform, wolfTransform], wolfGraph.Nodes[2].Prototypes);

        // the base compiles independently, without the derived prototype's children
        Assert.Equal(["critter", "critter/Transform"], critterGraph.Nodes.Select(node => node.Path));
        Assert.Equal([critterTransform], critterGraph.Nodes[1].Prototypes);
    }

    [Fact]
    public void Inheritance_InheritsChildrenWhenDerivedHasNone()
    {
        var critter = Configure<Pawn>("critter");
        critter.Component<Transform>();
        var wolf = Configure<Wolf>("wolf", baseId: "critter");

        Assert.Equal(["wolf", "wolf/Transform"], Compile(wolf).Nodes.Select(node => node.Path));
    }

    [Fact]
    public void Inheritance_OnlyCompilesTheGraphOfThePrototypeBeingCompiled()
    {
        // the base alone is invalid: its mover has no transform, which only derived prototypes provide
        var critter = Configure<Pawn>("critter", isAbstract: true);
        critter.Component<Mover>();
        var wolf = Configure<Wolf>("wolf", baseId: "critter");
        wolf.Component<Transform>();

        Assert.Throws<ComponentGraphException>(() => Compile(critter));
        Assert.Equal(["wolf", "wolf/Mover", "wolf/Transform"], Compile(wolf).Nodes.Select(node => node.Path));
    }

    [Fact]
    public void GraphConfig_IsEagerOnTopLevelEntitiesOnly()
    {
        var pawn = Configure<Pawn>("pawn");
        var rider = pawn.Component<Rider>(); // an owned entity, part of the pawn's graph

        Assert.True(pawn.Config[ComponentGraphConfig.SlotName]?.HasConfig);
        Assert.Null(rider.Config[ComponentGraphConfig.SlotName]);
        Assert.Equal(["pawn", "pawn/Rider"], Compile(pawn).Nodes.Select(node => node.Path));
    }

    [Fact]
    public void Inheritance_ResetDiscardsEarlierLayers()
    {
        var critter = Configure<Pawn>("critter");
        critter.Component<Transform>();
        var wolf = Configure<Wolf>("wolf", baseId: "critter");
        var wolfTransform = wolf.Component<Transform>();
        wolfTransform.Config.Reset();

        Assert.Equal([wolfTransform], Compile(wolf).Nodes.Single(node => node.Path == "wolf/Transform").Prototypes);
    }

    [Fact]
    public void Children_AreBuiltInLevelsNestedWithinTheEntityBuild()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Mover>().Component<Wheel>();
        pawn.Component<Transform>();

        var blueprint = pawn.Compile(new BlueprintCompileRequest(Container));
        var graph = blueprint.ComponentGraph!;

        // the entity's own build is the top level
        Assert.True(blueprint.Context.TryGetValue<PrototypeContext>(out var entityLevel));
        Assert.Same(pawn, entityLevel.Prototype);
        Assert.True(entityLevel.IsRoot);
        Assert.Same(entityLevel, entityLevel.Root);
        Assert.Null(graph.Root.Blueprint);

        // each child is compiled in its own level, nested within its parent's
        var mover = Node(graph, "pawn/Mover");
        var wheel = Node(graph, "pawn/Mover/Wheel");
        Assert.True(wheel.Blueprint!.Context.TryGetValue<PrototypeContext>(out var wheelLevel));
        Assert.Same(wheel.Prototype, wheelLevel.Prototype);
        Assert.Same(mover.Prototype, wheelLevel.Owner!.Prototype);
        Assert.Same(pawn, wheelLevel.Root.Prototype);

        // a nested level's context is its own: it reaches up rather than inheriting the entity's
        Assert.False(wheel.Blueprint.Context.ContainsKey<ComponentGraph>());
    }

    [Fact]
    public void Children_BlueprintsApplyEveryLayer()
    {
        var critter = Configure<Pawn>("critter");
        critter.Component<Transform>().Context<Tint>().Property(x => x.Primary).ValueFactory = _ => "red";
        var wolf = Configure<Wolf>("wolf", baseId: "critter");
        wolf.Component<Transform>().Context<Tint>().Property(x => x.Accent).ValueFactory = _ => "green";

        var transform = Node(Compile(wolf), "wolf/Transform");

        Assert.True(transform.Blueprint!.Context.TryGetValue<Tint>(out var tint));
        Assert.Equal(("red", "green"), (tint.Primary, tint.Accent));
    }

    [Fact]
    public void Children_OfANestedPrototypesBaseAreContributed()
    {
        // a standalone component prototype, used as the base of a child component
        var template = (IComponentPrototype)ComponentRegistry.Configure<Mover>(Symbol.For("mover_template"));
        template.Component<Wheel>();

        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Transform>();
        var mover = pawn.Component<Mover>();
        mover.Base = template;

        var graph = Compile(pawn);

        Assert.Equal(
            ["pawn", "pawn/Mover", "pawn/Mover/Wheel", "pawn/Transform"],
            graph.Nodes.Select(node => node.Path)
        );
        Assert.Equal([mover], Node(graph, "pawn/Mover").Prototypes);
    }

    [Fact]
    public void Dependencies_ResolveThroughTheirSelectors()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Transform>();
        pawn.Component<Brain>();
        pawn.Component<Mover>().Component<Wheel>();

        var graph = Compile(pawn);
        var transform = Node(graph, "pawn/Transform");
        var mover = Node(graph, "pawn/Mover");

        // default (siblings)
        Assert.Same(transform, Assert.Single(mover.Dependencies).Target);
        // parent
        Assert.Same(mover, Assert.Single(Node(graph, "pawn/Mover/Wheel").Dependencies).Target);
        // interface, optional
        var body = Assert.Single(Node(graph, "pawn/Brain").Dependencies);
        Assert.Same(transform, body.Target);
        Assert.Equal("body", body.Dependency.Name);
    }

    [Fact]
    public void Dependencies_ExactRequiresTheExactType()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Head>();
        pawn.Component<ExactLooker>();
        pawn.Component<LooseLooker>();

        var graph = Compile(pawn);

        // Head derives from Transform: it satisfies a loose dependency on Transform, but not an exact one
        Assert.False(Assert.Single(Node(graph, "pawn/ExactLooker").Dependencies).IsResolved);
        Assert.Same(Node(graph, "pawn/Head"), Assert.Single(Node(graph, "pawn/LooseLooker").Dependencies).Target);
    }

    [Fact]
    public void DependencyOrder_PlacesDependenciesFirst()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Mover>().Component<Wheel>();
        pawn.Component<Transform>();

        var order = Compile(pawn).DependencyOrder.Select(node => node.Path).ToList();

        Assert.Equal(4, order.Count);
        Assert.True(order.IndexOf("pawn/Transform") < order.IndexOf("pawn/Mover"));
        Assert.True(order.IndexOf("pawn/Mover") < order.IndexOf("pawn/Mover/Wheel"));
    }

    [Fact]
    public void Errors_AreCollectedAcrossTheGraph()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Transform>();
        pawn.Component<Transform>("head");
        pawn.Component<Mover>(); // two sibling transforms: ambiguous
        pawn.Component<Wheel>(); // parent is the pawn, not a mover: missing

        var ex = Assert.Throws<ComponentGraphException>(() => Compile(pawn));

        Assert.Same(pawn, ex.Prototype);
        Assert.Equal(2, ex.Errors.Count);
        Assert.Contains(ex.Errors, e => e.StartsWith("pawn/Mover:") && e.Contains("is ambiguous"));
        Assert.Contains(ex.Errors, e => e.StartsWith("pawn/Wheel:") && e.Contains("is not satisfied"));
    }

    [Fact]
    public void Errors_ReportDependencyCyclesWithTheirPath()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<CycleA>();
        pawn.Component<CycleB>();

        var ex = Assert.Throws<ComponentGraphException>(() => Compile(pawn));

        Assert.Equal("Dependency cycle: pawn/CycleA -> pawn/CycleB -> pawn/CycleA.", Assert.Single(ex.Errors));
    }

    [Fact]
    public void Errors_ReportAbstractComponentsAndSchemaFailures()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<AbstractPart>();
        pawn.Component<BrokenSchema>();

        var ex = Assert.Throws<ComponentGraphException>(() => Compile(pawn));

        Assert.Equal(2, ex.Errors.Count);
        Assert.Contains(ex.Errors, e => e.StartsWith("pawn/AbstractPart:") && e.Contains("is abstract"));
        Assert.Contains(ex.Errors, e => e.StartsWith("pawn/BrokenSchema:") && e.Contains("Invalid schema"));
        Assert.IsType<ComponentSchemaException>(ex.InnerException);
    }

    private IComponentPrototype Configure<TEntity>(string id, bool isAbstract = false, string? baseId = null)
        where TEntity : Entity =>
        (IComponentPrototype)
            Registry.Configure<TEntity>(
                Symbol.For(id),
                isAbstract,
                baseId is null ? default(Maybe<Symbol>) : Symbol.For(baseId)
            );

    private ComponentGraph Compile(IComponentPrototype prototype) =>
        prototype.Compile(new BlueprintCompileRequest(Container)).ComponentGraph
        ?? throw new InvalidOperationException("No component graph was compiled.");

    private static ComponentNode Node(ComponentGraph graph, string path) =>
        graph.Nodes.Single(node => node.Path == path);

    public class Fixture() : PhaseFixture<SimLynxTestApp, DesignPhase>(options: new() { ShouldRunPhase = false })
    {
        protected override void ConfigureContainer(ContainerBuilder builder)
        {
            base.ConfigureContainer(builder);

            builder.RegisterComponent<Mover.Def>();
            builder.RegisterComponent<Wheel.Def>();
            builder.RegisterComponent<Brain.Def>();
            builder.RegisterComponent<ExactLooker.Def>();
            builder.RegisterComponent<LooseLooker.Def>();
            builder.RegisterComponent<CycleA.Def>();
            builder.RegisterComponent<CycleB.Def>();
            builder.RegisterComponent<BrokenSchema.Def>();
        }
    }

    public class Pawn(IComponentContextInfo ctx) : Entity(ctx);

    public class Wolf(IComponentContextInfo ctx) : Pawn(ctx);

    public class Rider(IComponentContextInfo ctx) : Entity(ctx);

    internal sealed class Tint : IBlueprintContext, IPrototypeSubject
    {
        public string Primary { get; set; } = "none";
        public string Accent { get; set; } = "none";
    }

    public interface IPositioned;

    public class Transform(IComponentContextInfo ctx) : Component(ctx), IPositioned;

    public class Head(IComponentContextInfo ctx) : Transform(ctx);

    public class Mover(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<Transform> transform = default;

        internal sealed class Def : ComponentSchemaDefinition<Mover>
        {
            public override void Configure(IComponentSchemaBuilder<Mover> builder) =>
                builder.Dependency(x => x.transform).Required();
        }
    }

    public class Wheel(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<Mover> mover = default;

        internal sealed class Def : ComponentSchemaDefinition<Wheel>
        {
            public override void Configure(IComponentSchemaBuilder<Wheel> builder) =>
                builder.Dependency(x => x.mover).FromParent().Required();
        }
    }

    public class Brain(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<IPositioned> body = default;

        internal sealed class Def : ComponentSchemaDefinition<Brain>
        {
            public override void Configure(IComponentSchemaBuilder<Brain> builder) => builder.Dependency(x => x.body);
        }
    }

    public class ExactLooker(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<Transform> target = default;

        internal sealed class Def : ComponentSchemaDefinition<ExactLooker>
        {
            public override void Configure(IComponentSchemaBuilder<ExactLooker> builder) =>
                builder.Dependency(x => x.target).Exact();
        }
    }

    public class LooseLooker(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<Transform> target = default;

        internal sealed class Def : ComponentSchemaDefinition<LooseLooker>
        {
            public override void Configure(IComponentSchemaBuilder<LooseLooker> builder) =>
                builder.Dependency(x => x.target);
        }
    }

    public class CycleA(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<CycleB> other = default;

        internal sealed class Def : ComponentSchemaDefinition<CycleA>
        {
            public override void Configure(IComponentSchemaBuilder<CycleA> builder) => builder.Dependency(x => x.other);
        }
    }

    public class CycleB(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<CycleA> other = default;

        internal sealed class Def : ComponentSchemaDefinition<CycleB>
        {
            public override void Configure(IComponentSchemaBuilder<CycleB> builder) => builder.Dependency(x => x.other);
        }
    }

    public abstract class AbstractPart(IComponentContextInfo ctx) : Component(ctx);

    public class BrokenSchema(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly InstanceState<int> value = default;

        internal sealed class Def : ComponentSchemaDefinition<BrokenSchema>
        {
            public override void Configure(IComponentSchemaBuilder<BrokenSchema> builder)
            {
                builder.State(x => x.value);
                builder.ManagedState(x => x.value);
            }
        }
    }
}
