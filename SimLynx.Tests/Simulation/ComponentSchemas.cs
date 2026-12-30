using System;
using System.Linq;
using System.Reflection;
using Autofac;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;
using SimLynx.Design;
using SimLynx.Simulation.ComponentModel;
using SimLynx.Simulation.ComponentModel.Schema;
using SimLynx.Testing;

namespace SimLynx.Tests.Simulation;

public class ComponentSchemas(ComponentSchemas.Fixture fixture) : IClassFixture<ComponentSchemas.Fixture>
{
    private IComponentSchemaResolver Resolver => fixture.PhaseScope.Resolve<IComponentSchemaResolver>();

    [Fact]
    public void Declarations_AreOrderedFromOldestBaseDefinition()
    {
        var schema = Resolver.GetSchema(typeof(DerivedComponent));

        Assert.Equal(typeof(DerivedComponent), schema.ComponentType);
        Assert.Collection(
            schema.States,
            state => AssertState(state, typeof(BaseComponent), "health", "health", typeof(int)),
            // same field name as the base's private field, but a distinct declaration with its own tag
            state => AssertState(state, typeof(DerivedComponent), "health", "derived_health", typeof(float))
        );
        Assert.Collection(
            schema.Dependencies,
            dependency =>
                Assert.Equal(("target", typeof(TargetComponent)), (dependency.Name, dependency.DependencyType)),
            dependency => Assert.Equal(("other", typeof(ITargetContract)), (dependency.Name, dependency.DependencyType))
        );

        static void AssertState(
            IComponentStateSchema state,
            Type declaringType,
            string name,
            string tag,
            Type stateType
        )
        {
            Assert.Equal(declaringType, state.DeclaringType);
            Assert.Equal(name, state.Name);
            Assert.Equal(new Identifier(Symbol.For(tag)), state.Tag);
            Assert.Equal(stateType, state.StateType);
        }
    }

    [Fact]
    public void Declarations_OnlyIncludeDeclaredMembers()
    {
        var schema = Resolver.GetSchema(typeof(BaseComponent));

        // BaseComponent.undeclared is an InstanceState field, but its definition never declares it
        Assert.Equal("health", Assert.Single(schema.States).Name);
    }

    [Fact]
    public void Definitions_ApplyFromOldestBaseToComponentType()
    {
        var dependency = Resolver.GetSchema(typeof(DerivedComponent)).Dependencies.Single(d => d.Name == "target");

        // the base definition configures the parent selector first, then the derived definition adds siblings
        Assert.Equal([ParentSelector.Instance, SiblingSelector.Instance], dependency.Selectors);
        Assert.Equal(DependencyResolutionModes.Required | DependencyResolutionModes.Exact, dependency.ResolutionMode);

        // the base type's own schema is unaffected by the derived type's definition
        var baseDependency = Resolver.GetSchema(typeof(BaseComponent)).Dependencies.Single();
        Assert.Equal([ParentSelector.Instance], baseDependency.Selectors);
        Assert.Equal(DependencyResolutionModes.Required, baseDependency.ResolutionMode);
    }

    [Fact]
    public void Dependencies_DefaultToSiblingSelectorAndDefaultMode()
    {
        var dependency = Resolver.GetSchema(typeof(DerivedComponent)).Dependencies.Single(d => d.Name == "other");

        Assert.Equal([SiblingSelector.Instance], dependency.Selectors);
        Assert.Equal(DependencyResolutionModes.Default, dependency.ResolutionMode);
    }

    [Fact]
    public void Schemas_AreCachedAndSharedWithTypedResolver()
    {
        var schema = Resolver.GetSchema(typeof(DerivedComponent));

        Assert.Same(schema, Resolver.GetSchema(typeof(DerivedComponent)));
        Assert.Same(schema, fixture.PhaseScope.Resolve<IComponentSchemaResolver<DerivedComponent>>().GetSchema());
    }

    [Fact]
    public void Schemas_AreEmptyWithoutDefinitions()
    {
        var schema = Resolver.GetSchema(typeof(TargetComponent));

        Assert.Empty(schema.States);
        Assert.Empty(schema.Dependencies);
    }

    [Fact]
    public void Entity_SchemaCompilesWithRegisteredDefinition()
    {
        Assert.Equal(typeof(Entity), Resolver.GetSchema(typeof(Entity)).ComponentType);
    }

    [Theory]
    [InlineData(typeof(PropertyHandleComponent), "must be a field")]
    [InlineData(typeof(StaticHandleComponent), "must be an instance field")]
    [InlineData(typeof(ForeignFieldComponent), "is not declared by")]
    [InlineData(typeof(MismatchedDependencyComponent), "was declared as")]
    public void Definitions_RejectInvalidDeclarations(Type componentType, string expectedError)
    {
        var ex = Assert.Throws<ComponentSchemaException>(() => Resolver.GetSchema(componentType));

        Assert.Equal(componentType, ex.ComponentType);
        Assert.Contains(expectedError, Assert.IsType<ArgumentException>(ex.InnerException).Message);
        Assert.Contains($"{componentType}+Def", Assert.Single(ex.Errors)); // names the failing definition
    }

    [Fact]
    public void Selectors_MustDirectlySelectAField()
    {
        var ex = Assert.Throws<ComponentSchemaException>(() => Resolver.GetSchema(typeof(PropertySelectorComponent)));

        Assert.Contains("must directly select a field", Assert.IsType<ArgumentException>(ex.InnerException).Message);
    }

    [Fact]
    public void Build_RejectsDuplicateTags()
    {
        var ex = Assert.Throws<ComponentSchemaException>(() => Resolver.GetSchema(typeof(DuplicateTagComponent)));

        var error = Assert.Single(ex.Errors);
        Assert.Contains("first, second", error);
        Assert.Contains($"share the tag '{new Identifier(Symbol.For("shared"))}'", error);
    }

    [Fact]
    public void States_RecordTheirDeclaredStyle()
    {
        var states = Resolver.GetSchema(typeof(StyledComponent)).States.ToDictionary(state => state.Name);

        Assert.True(states["position"].IsUnmanaged);
        Assert.False(states["name"].IsUnmanaged);
        Assert.False(states["inventory"].IsUnmanaged);
        Assert.Equal(typeof(ManagedStruct), states["inventory"].StateType);

        // style-filtered extensions were applied through the typed builders
        Assert.Equal(new Identifier(Symbol.For("unmanaged"), Symbol.For("position")), states["position"].Tag);
        Assert.Equal(new Identifier(Symbol.For("managed"), Symbol.For("name")), states["name"].Tag);
    }

    [Fact]
    public void States_CannotBeRedeclaredWithAnotherStyle()
    {
        var ex = Assert.Throws<ComponentSchemaException>(() => Resolver.GetSchema(typeof(RestyledComponent)));

        Assert.Contains(
            "already declared as an unmanaged state",
            Assert.IsType<ArgumentException>(ex.InnerException).Message
        );
    }

    [Fact]
    public void Resolver_RejectsNonComponentTypes()
    {
        Assert.Throws<ArgumentException>(() => Resolver.GetSchema(typeof(string)));
    }

    public class Fixture() : PhaseFixture<SimLynxTestApp, DesignPhase>(options: new() { ShouldRunPhase = false })
    {
        protected override void ConfigureContainer(ContainerBuilder builder)
        {
            base.ConfigureContainer(builder);

            builder.RegisterComponent<BaseComponent.Def>();
            builder.RegisterComponent<DerivedComponent.Def>();
            builder.RegisterComponent<PropertyHandleComponent.Def>();
            builder.RegisterComponent<StaticHandleComponent.Def>();
            builder.RegisterComponent<ForeignFieldComponent.Def>();
            builder.RegisterComponent<MismatchedDependencyComponent.Def>();
            builder.RegisterComponent<PropertySelectorComponent.Def>();
            builder.RegisterComponent<DuplicateTagComponent.Def>();
            builder.RegisterComponent<StyledComponent.Def>();
            builder.RegisterComponent<RestyledComponent.Def>();
        }
    }

    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public interface ITargetContract;

    public class TargetComponent(IComponentContextInfo ctx) : Component(ctx), ITargetContract;

    public class BaseComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly InstanceState<int> health = default;

        // never declared, so not part of the schema (protected, since an undeclared private handle warns as unused)
        protected readonly InstanceState<int> undeclared = default;

        protected readonly ComponentRef<TargetComponent> target = default;

        internal sealed class Def : ComponentSchemaDefinition<BaseComponent>
        {
            public override void Configure(IComponentSchemaBuilder<BaseComponent> builder)
            {
                builder.State(x => x.health);
                builder.Dependency(x => x.target).FromParent().Required();
            }
        }
    }

    public class DerivedComponent(IComponentContextInfo ctx) : BaseComponent(ctx)
    {
        private readonly InstanceState<float> health = default;

        private readonly ComponentRef<ITargetContract> other = default;

        internal new sealed class Def : ComponentSchemaDefinition<DerivedComponent>
        {
            public override void Configure(IComponentSchemaBuilder<DerivedComponent> builder)
            {
                builder.State(x => x.health).WithTag("derived_health");
                builder.Dependency(x => x.other);

                // further configures the dependency declared by the base definition
                builder.Dependency(x => x.target).FromSiblings().Exact();
            }
        }
    }

    public class PropertyHandleComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private InstanceState<int> Health { get; } = default;

        internal sealed class Def : ComponentSchemaDefinition<PropertyHandleComponent>
        {
            public override void Configure(IComponentSchemaBuilder<PropertyHandleComponent> builder)
            {
                builder.State<int>(typeof(PropertyHandleComponent).GetProperty(nameof(Health), AnyInstance)!);
            }
        }
    }

    public class StaticHandleComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private static readonly InstanceState<int> health = default;

        internal sealed class Def : ComponentSchemaDefinition<StaticHandleComponent>
        {
            public override void Configure(IComponentSchemaBuilder<StaticHandleComponent> builder)
            {
                builder.State<int>(
                    typeof(StaticHandleComponent).GetField(
                        nameof(health),
                        BindingFlags.Static | BindingFlags.NonPublic
                    )!
                );
            }
        }
    }

    public class ForeignFieldComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        internal sealed class Def : ComponentSchemaDefinition<ForeignFieldComponent>
        {
            public override void Configure(IComponentSchemaBuilder<ForeignFieldComponent> builder)
            {
                // a field of an unrelated component type
                builder.Dependency<TargetComponent>(typeof(BaseComponent).GetField("target", AnyInstance)!);
            }
        }
    }

    public class MismatchedDependencyComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly ComponentRef<TargetComponent> target = default;

        internal sealed class Def : ComponentSchemaDefinition<MismatchedDependencyComponent>
        {
            public override void Configure(IComponentSchemaBuilder<MismatchedDependencyComponent> builder)
            {
                // declared as a TargetComponent dependency, configured as an ITargetContract one
                builder.Dependency<ITargetContract>(
                    typeof(MismatchedDependencyComponent).GetField(nameof(target), AnyInstance)!
                );
            }
        }
    }

    public class PropertySelectorComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private InstanceState<int> Health { get; } = default;

        internal sealed class Def : ComponentSchemaDefinition<PropertySelectorComponent>
        {
            public override void Configure(IComponentSchemaBuilder<PropertySelectorComponent> builder)
            {
                builder.State(x => x.Health);
            }
        }
    }

    public class DuplicateTagComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly InstanceState<int> first = default;
        private readonly InstanceState<int> second = default;

        internal sealed class Def : ComponentSchemaDefinition<DuplicateTagComponent>
        {
            public override void Configure(IComponentSchemaBuilder<DuplicateTagComponent> builder)
            {
                builder.State(x => x.first).WithTag("shared");
                builder.State(x => x.second).WithTag("shared");
            }
        }
    }

    public struct ManagedStruct
    {
        public string[] Items;
    }

    public class StyledComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly InstanceState<System.Numerics.Vector3> position = default;
        private readonly InstanceState<string> name = default;
        private readonly InstanceState<ManagedStruct> inventory = default;

        internal sealed class Def : ComponentSchemaDefinition<StyledComponent>
        {
            public override void Configure(IComponentSchemaBuilder<StyledComponent> builder)
            {
                builder.State(x => x.position).WithUnmanagedTag("position");
                builder.ManagedState(x => x.name).WithManagedTag("name");
                builder.ManagedState(x => x.inventory);
            }
        }
    }

    public class RestyledComponent(IComponentContextInfo ctx) : Component(ctx)
    {
        private readonly InstanceState<int> count = default;

        internal sealed class Def : ComponentSchemaDefinition<RestyledComponent>
        {
            public override void Configure(IComponentSchemaBuilder<RestyledComponent> builder)
            {
                builder.State(x => x.count);
                builder.ManagedState(x => x.count);
            }
        }
    }
}

/// <summary>
/// Extensions which only apply to one style of state builder, as consumers would write them.
/// </summary>
internal static class StyleFilteredStateExtensions
{
    extension<TValue, TStyle>(IComponentStateBuilder<TValue, TStyle> @this)
        where TValue : notnull
        where TStyle : UnmanagedStateStyle
    {
        public IComponentStateBuilder<TValue, TStyle> WithUnmanagedTag(string name) =>
            @this.WithTag(new(Symbol.For("unmanaged"), Symbol.For(name)));
    }

    extension<TValue, TStyle>(IComponentStateBuilder<TValue, TStyle> @this)
        where TValue : notnull
        where TStyle : ManagedStateStyle
    {
        public IComponentStateBuilder<TValue, TStyle> WithManagedTag(string name) =>
            @this.WithTag(new(Symbol.For("managed"), Symbol.For(name)));
    }
}
