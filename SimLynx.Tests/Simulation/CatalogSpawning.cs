using System.Collections.Generic;
using System.Linq;
using Autofac;
using SimLynx.Design;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel;
using SimLynx.Simulation.ComponentModel.Prototyping;
using SimLynx.Simulation.ComponentModel.Schema;
using SimLynx.Testing;

namespace SimLynx.Tests.Simulation;

/// <summary>
/// Spawning entities from a blueprint catalog, rather than from directly compiled blueprints.
/// </summary>
/// <remarks>
/// The simulation's <see cref="IBlueprintCatalog{TSubject}"/> is the prototype registry compiled in the simulation's
/// (nested) scope. The simulation phase itself cannot be entered yet (its metronome is not registered), so this
/// compiles the registry the same way, in a scope nested within the design phase's.
/// </remarks>
public class CatalogSpawning(CatalogSpawning.Fixture fixture) : IClassFixture<CatalogSpawning.Fixture>
{
    private ILifetimeScope Container => fixture.PhaseScope;

    [Fact]
    public void Catalog_SpawnsEntitiesWithTheirComponentTrees()
    {
        // prototypes are configured in the design-scoped registry, before the catalog is compiled
        var registry = (PrototypeRegistry<Entity>)Container.Resolve<IPrototypeRegistry<Entity>>();
        var critter = (IComponentPrototype)registry.Configure<Pawn>(Symbol.For("critter"), isAbstract: true);
        critter.Component<Transform>();
        var wolf = (IComponentPrototype)registry.Configure<Pawn>(Symbol.For("wolf"), baseId: Symbol.For("critter"));
        wolf.Component<Mover>();

        // compiled as the simulation's catalog is, in a nested scope; through the typed view, as IBlueprintCatalog<T> is
        // also a dictionary of untyped blueprints, so its own lookups are ambiguous
        using var scope = Container.BeginLifetimeScope();
        IReadOnlyDictionary<Identifier, IBlueprint<Entity>> catalog = registry.Compile(
            new BlueprintCompileRequest(scope)
        );

        // abstract prototypes are not compiled into the catalog
        Assert.False(catalog.ContainsKey(Symbol.For("critter")));

        var entity = catalog[Symbol.For("wolf")].CreateInstance(scope);
        var tree = entity.Components;

        Assert.IsType<Pawn>(entity);
        Assert.True(tree.IsPublished);
        Assert.Equal(["wolf", "wolf/Mover", "wolf/Transform"], tree.Graph.Nodes.Select(node => node.Path));
        var mover = (Mover)tree[tree.Graph.Nodes[1]];
        Assert.Same(tree[tree.Graph.Nodes[2]], mover.TransformRef.Component);
    }

    public class Fixture() : PhaseFixture<SimLynxTestApp, DesignPhase>(options: new() { ShouldRunPhase = false })
    {
        protected override void ConfigureContainer(ContainerBuilder builder)
        {
            base.ConfigureContainer(builder);

            builder.RegisterComponent<Mover.Def>();
        }
    }

    public class Pawn(IComponentContextInfo ctx) : Entity(ctx);

    public class Transform(IComponentContextInfo ctx) : Component(ctx);

    public class Mover(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<Transform> transform = default;

        public ComponentRef<Transform> TransformRef => transform;

        internal sealed class Def : ComponentSchemaDefinition<Mover>
        {
            public override void Configure(IComponentSchemaBuilder<Mover> builder) =>
                builder.Dependency(x => x.transform).Required();
        }
    }
}
