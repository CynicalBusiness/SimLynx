using System;
using System.Collections.Generic;
using System.Linq;
using Autofac;
using SimLynx.Design;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Design.Prototyping.Properties;
using SimLynx.Simulation.ComponentModel;
using SimLynx.Simulation.ComponentModel.Graphs;
using SimLynx.Simulation.ComponentModel.Prototyping;
using SimLynx.Simulation.ComponentModel.Schema;
using SimLynx.Testing;

namespace SimLynx.Tests.Simulation;

public class EntitySpawning(EntitySpawning.Fixture fixture) : IClassFixture<EntitySpawning.Fixture>, IDisposable
{
    private ILifetimeScope Container => fixture.PhaseScope;

    private PrototypeRegistry<Entity> Registry =>
        (PrototypeRegistry<Entity>)Container.Resolve<IPrototypeRegistry<Entity>>();

    private List<string> Log => Container.Resolve<SpawnLog>().Entries;

    public void Dispose()
    {
        Registry.Clear();
        Log.Clear();
    }

    [Fact]
    public void Spawn_AssemblesTheWholeTree()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Mover>().Component<Wheel>();
        pawn.Component<Transform>();
        var blueprint = Compile(pawn);

        var entity = Spawn<Pawn>(blueprint);

        var tree = entity.Components;
        var graph = blueprint.ComponentGraph!;
        Assert.True(tree.IsPublished);
        Assert.Same(entity, tree.Entity);
        Assert.Same(graph, tree.Graph);
        Assert.Equal(graph.Nodes.Select(node => node.ComponentType), tree.Components.Select(c => c.GetType()));

        foreach (var node in graph.Nodes)
        {
            var component = tree[node];
            var info = ((IProbe)component).Info;
            Assert.Same(node, info.Node);
            Assert.Same(node.Prototype, info.Prototype);
            Assert.Same(node.Prototype, component.Prototype);
            Assert.Equal(node.Name, info.Name);
            Assert.Same(tree, info.Tree);
            Assert.Same(component, tree[node.Address]);
        }
    }

    [Fact]
    public void Spawn_BindsReferencesBeforeInitializingBottomUp()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Mover>().Component<Wheel>();
        pawn.Component<Transform>();

        var tree = Spawn<Pawn>(Compile(pawn)).Components;

        var mover = (Mover)Find(tree, "pawn/Mover");
        var wheel = (Wheel)Find(tree, "pawn/Mover/Wheel");
        Assert.Same(Find(tree, "pawn/Transform"), mover.TransformRef.Component);
        Assert.Same(mover, wheel.MoverRef.Component);

        // children before parents; movers and wheels also read their references while initializing
        Assert.Equal(["pawn/Transform", "pawn/Mover/Wheel", "pawn/Mover", "pawn"], Log);
    }

    [Fact]
    public void Spawn_LeavesUnsatisfiedOptionalReferencesUnbound()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Brain>();

        var brain = (Brain)Find(Spawn<Pawn>(Compile(pawn)).Components, "pawn/Brain");

        Assert.False(brain.CameraRef.IsBound);
        Assert.False(brain.CameraRef.TryGet(out _));
        Assert.Throws<InvalidOperationException>(() => brain.CameraRef.Component);
    }

    [Fact]
    public void Spawn_AppliesTheConfigurationOfEveryLayer()
    {
        var critter = Configure<Pawn>("critter");
        critter.Component<Transform>().Property(x => x.Scale).ValueFactory = _ => 2f;
        var wolf = Configure<Wolf>("wolf", baseId: "critter");
        wolf.Component<Transform>().Property(x => x.Scale).Configure((scale, _) => scale * 3);

        var tree = Spawn<Wolf>(Compile(wolf)).Components;

        Assert.IsType<Wolf>(tree.Entity);
        Assert.Equal(6f, ((Transform)Find(tree, "wolf/Transform")).Scale);
    }

    [Fact]
    public void Spawn_CreatesIndependentTrees()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Transform>();
        var blueprint = Compile(pawn);

        var first = Spawn<Pawn>(blueprint).Components;
        var second = Spawn<Pawn>(blueprint).Components;

        Assert.NotSame(first, second);
        Assert.Same(first.Graph, second.Graph);
        Assert.NotSame(Find(first, "pawn/Transform"), Find(second, "pawn/Transform"));
    }

    [Fact]
    public void Spawn_InitializationFailureDiscardsTheTree()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Faulty>();
        pawn.Component<Tracker>();

        var ex = Assert.Throws<ComponentAssemblyException>(() => Spawn<Pawn>(Compile(pawn)));

        Assert.Equal("initialization", ex.Stage);
        Assert.Equal("pawn/Faulty", ex.Node.Path);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        // the tracker initialized first (reverse order), then was disposed with the discarded tree
        Assert.Equal(["pawn/Tracker", "disposed pawn/Tracker"], Log);
    }

    [Fact]
    public void Spawn_ConstructionFailureDiscardsTheTree()
    {
        var pawn = Configure<Pawn>("pawn");
        pawn.Component<Tracker>();
        pawn.Component<Unconstructible>();

        var ex = Assert.Throws<ComponentAssemblyException>(() => Spawn<Pawn>(Compile(pawn)));

        Assert.Equal("construction", ex.Stage);
        Assert.Equal("pawn/Unconstructible", ex.Node.Path);
        Assert.Equal(["disposed pawn/Tracker"], Log); // constructed, never initialized
    }

    private IComponentPrototype Configure<TEntity>(string id, string? baseId = null)
        where TEntity : Entity =>
        (IComponentPrototype)
            Registry.Configure<TEntity>(
                Symbol.For(id),
                baseId: baseId is null ? default(Maybe<Symbol>) : Symbol.For(baseId)
            );

    private IBlueprint Compile(IComponentPrototype prototype) =>
        prototype.Compile(new BlueprintCompileRequest(Container));

    private TEntity Spawn<TEntity>(IBlueprint blueprint)
        where TEntity : Entity => (TEntity)((IBlueprint<Entity>)blueprint).CreateInstance(Container);

    private static Component Find(ComponentTree tree, string path) =>
        tree[tree.Graph.Nodes.Single(node => node.Path == path)];

    public class Fixture() : PhaseFixture<SimLynxTestApp, DesignPhase>(options: new() { ShouldRunPhase = false })
    {
        protected override void ConfigureContainer(ContainerBuilder builder)
        {
            base.ConfigureContainer(builder);

            builder.RegisterType<SpawnLog>().SingleInstance();
            builder.RegisterComponent<Mover.Def>();
            builder.RegisterComponent<Wheel.Def>();
            builder.RegisterComponent<Brain.Def>();
        }
    }

    /// <summary>
    /// Records component lifecycle events; an injected service, so also shows components receive DI services.
    /// </summary>
    public sealed class SpawnLog
    {
        public List<string> Entries { get; } = [];
    }

    public interface IProbe
    {
        IComponentContextInfo Info { get; }
    }

    public interface ICamera;

    public class Pawn(IComponentContextInfo ctx, SpawnLog log) : Entity(ctx), IProbe
    {
        public IComponentContextInfo Info => Context;

        protected override void Initialize() => log.Entries.Add(Context.Node.Path);
    }

    public class Wolf(IComponentContextInfo ctx, SpawnLog log) : Pawn(ctx, log);

    public abstract class Probe(IComponentContextInfo ctx, SpawnLog log) : Component(ctx), IProbe
    {
        public IComponentContextInfo Info => Context;

        protected SpawnLog Log { get; } = log;

        protected override void Initialize() => Log.Entries.Add(Context.Node.Path);
    }

    public class Transform(IComponentContextInfo ctx, SpawnLog log) : Probe(ctx, log)
    {
        public float Scale { get; set; } = 1;
    }

    public class Mover(IComponentContextInfo ctx, SpawnLog log) : Probe(ctx, log)
    {
        private readonly ComponentRef<Transform> transform = default;

        public ComponentRef<Transform> TransformRef => transform;

        protected override void Initialize()
        {
            _ = transform.Component; // throws if not bound yet
            base.Initialize();
        }

        internal sealed class Def : ComponentSchemaDefinition<Mover>
        {
            public override void Configure(IComponentSchemaBuilder<Mover> builder) =>
                builder.Dependency(x => x.transform).Required();
        }
    }

    public class Wheel(IComponentContextInfo ctx, SpawnLog log) : Probe(ctx, log)
    {
        private readonly ComponentRef<Mover> mover = default;

        public ComponentRef<Mover> MoverRef => mover;

        protected override void Initialize()
        {
            _ = mover.Component; // throws if not bound yet
            base.Initialize();
        }

        internal sealed class Def : ComponentSchemaDefinition<Wheel>
        {
            public override void Configure(IComponentSchemaBuilder<Wheel> builder) =>
                builder.Dependency(x => x.mover).FromParent().Required();
        }
    }

    public class Brain(IComponentContextInfo ctx, SpawnLog log) : Probe(ctx, log)
    {
        private readonly ComponentRef<ICamera> camera = default;

        public ComponentRef<ICamera> CameraRef => camera;

        internal sealed class Def : ComponentSchemaDefinition<Brain>
        {
            public override void Configure(IComponentSchemaBuilder<Brain> builder) => builder.Dependency(x => x.camera);
        }
    }

    public class Faulty(IComponentContextInfo ctx, SpawnLog log) : Probe(ctx, log)
    {
        protected override void Initialize() => throw new InvalidOperationException("faulty");
    }

    public class Unconstructible : Probe
    {
        public Unconstructible(IComponentContextInfo ctx, SpawnLog log)
            : base(ctx, log) => throw new InvalidOperationException("unconstructible");
    }

    public class Tracker(IComponentContextInfo ctx, SpawnLog log) : Probe(ctx, log), IDisposable
    {
        public void Dispose() => Log.Entries.Add($"disposed {Context.Node.Path}");
    }
}
