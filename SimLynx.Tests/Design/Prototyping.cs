using System;
using Autofac;
using Autofac.Core.Registration;
using SimLynx.Core.Hooks;
using SimLynx.Design;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Design.Prototyping.Parameters;
using SimLynx.Design.Prototyping.Properties;
using SimLynx.Testing;

namespace SimLynx.Tests.Design;

public class Prototyping
{
    public class DesignTests(Fixture fixture) : IClassFixture<Fixture>, IDisposable
    {
        public static readonly Symbol OwnPrototypeId = Symbol.For("Own");
        public static readonly Symbol BasePrototypeId = Symbol.For("Base");
        public static readonly Symbol DerivedBaseTypePrototypeId = Symbol.For("DerivedBaseType");
        public static readonly Symbol DerivedTypePrototypeId = Symbol.For("DerivedType");
        public static readonly Symbol OtherPrototypeId = Symbol.For("Other");
        public static readonly Symbol UnknownPrototypeId = Symbol.For("Unknown");

        public ILifetimeScope Container => fixture.PhaseScope;

        public void Dispose()
        {
            // wipe the registry between tests to avoid cross-test contamination
            GetRegistry(Container).Clear();
        }

        [Fact]
        public void PrototypeModule_RegistersRequiredServices()
        {
            Assert.True(Container.TryResolve<IPrototypeRegistry<TestSubject>>(out var registry));
            ((PrototypeRegistry<TestSubject>)registry).Configure<TestSubject>(Symbol.For("test"));
        }

        [Fact]
        public void PrototypeModule_ThrowsIfSubjectTypeIsNotRegistered()
        {
            Assert.Throws<ComponentNotRegisteredException>(() =>
                Container.Resolve<IPrototypeRegistry<UnusedTestSubject>>()
            );
        }

        [Fact]
        public void Registry_HandlesWriteOfInitProperties()
        {
            var registry = GetRegistry(Container);

            // valid: initial configuration allows setting
            var own = registry.Configure<TestSubject>(OwnPrototypeId, isAbstract: true);
            var derived = registry.Configure<DerivedTestSubject>(DerivedTypePrototypeId, baseId: OwnPrototypeId);

            Assert.True(own.IsAbstract);
            Assert.Equal(own, derived.Base);

            // valid: non-initial configuration ignores attempts to change abstractness or base prototype if they match the existing values
            registry.Configure<TestSubject>(OwnPrototypeId, isAbstract: true, baseId: new(Symbol.Empty));
            registry.Configure<DerivedTestSubject>(DerivedTypePrototypeId, baseId: OwnPrototypeId);

            // valid: non-initial configuration with no init-only is allowed
            registry.Configure<TestSubject>(OwnPrototypeId);

            // invalid: attempts to change abstractness or base prototype after initial configuration throw
            Assert.Throws<ArgumentException>(() => registry.Configure<TestSubject>(OwnPrototypeId, isAbstract: false));
            Assert.Throws<ArgumentException>(() =>
                registry.Configure<DerivedTestSubject>(DerivedTypePrototypeId, baseId: OtherPrototypeId)
            );

            // valid: can broaden a prototype to a base subject type
            registry.Configure<TestSubject>(DerivedTypePrototypeId);

            // invalid: cannot narrow a prototype to a derived subject type
            Assert.Throws<ArgumentException>(() => registry.Configure<DerivedTestSubject>(OwnPrototypeId));
        }

        [Fact]
        public void Registry_SetsBasePrototype()
        {
            var registry = GetRegistry(Container);

            // valid: not specifying base and explicitly empty base sets null base
            var ownPrototype = registry.Configure<TestSubject>(OwnPrototypeId, baseId: new(Symbol.Empty));
            var basePrototype = registry.Configure<TestSubject>(BasePrototypeId, isAbstract: true);
            Assert.Null(ownPrototype.Base);
            Assert.Null(basePrototype.Base);

            // valid: derived prototype configures with known base
            var derivedPrototype = registry.Configure<TestSubject>(DerivedBaseTypePrototypeId, baseId: BasePrototypeId);
            Assert.Equal(derivedPrototype.Base, basePrototype);

            // invalid: derived prototype fails where base prototype is unknown
            Assert.Throws<ArgumentException>(() =>
                registry.Configure<TestSubject>(OtherPrototypeId, baseId: UnknownPrototypeId)
            );
        }

        [Fact]
        public void Prototype_ProvidesBuiltinConfigSlots()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);

            // valid: builtin slots exist, including untyped configs
            Assert.IsType<PrototypePropertiesConfig<TestSubject>>(
                prototype.Config[PrototypePropertiesConfig.SlotName]?.Config
            );
            Assert.IsType<ParametersPrototypeConfig>(prototype.Config[ParametersPrototypeConfig.SlotName]?.Config);
            Assert.IsType<BasePrototypeConfig<TestSubject>>(prototype.Config[BasePrototypeConfig.SlotName]?.Config);

            // valid: unknown slot returns null
            Assert.Null(prototype.Config[UnknownPrototypeId]);
        }

        [Fact]
        public void Compile_AppliesOwnPropertyConfigs()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            prototype.Property(x => x.Text).ValueFactory = _ => "configured";

            var subject = prototype.Compile(Container).CreateInstance(Container);

            Assert.Equal("configured", subject.Text);
            Assert.Same(prototype, subject.Prototype);
        }

        [Fact]
        public void CreateInstance_WorksThroughTheNonGenericBlueprint()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            IBlueprint blueprint = prototype.Compile(Container);

            // valid: options for the subject type (or a base of it, as options are contravariant)
            Assert.IsType<TestSubject>(blueprint.CreateInstance(new BlueprintCreateRequest<TestSubject>(Container)));
            Assert.IsType<TestSubject>(blueprint.CreateInstance(new BlueprintCreateRequest<object>(Container)));

            // invalid: options for an unrelated subject type
            Assert.Throws<ArgumentException>(() =>
                blueprint.CreateInstance(new BlueprintCreateRequest<string>(Container))
            );
        }

        [Fact]
        public void Compile_AppliesBaseLayersBeforeOwnConfig()
        {
            var layer = GetPrototype<TestSubject>(Container, BasePrototypeId);
            layer.Property(x => x.RequiredText).ValueFactory = _ => "required";
            layer.Property(x => x.Text).ValueFactory = _ => "layer";
            var prototype = GetPrototype<DerivedTestSubject>(Container, DerivedTypePrototypeId);
            prototype.Property(x => x.Text).Configure((value, _) => value + "-own");

            var blueprint = prototype.Compile(new BlueprintCompileRequest(Container) { BaseLayers = [layer] });
            var subject = blueprint.CreateInstance(Container);

            // valid: the layer applies like a base, but is not one
            Assert.Equal("layer-own", subject.Text);
            Assert.Null(prototype.Base);
        }

        [Fact]
        public void Compile_RejectsInvalidBaseLayers()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            var derived = GetPrototype<DerivedTestSubject>(Container, DerivedTypePrototypeId);

            // invalid: the prototype itself, or a layer for a more derived subject
            Assert.Throws<ArgumentException>(() =>
                prototype.Compile(new BlueprintCompileRequest(Container) { BaseLayers = [prototype] })
            );
            Assert.Throws<ArgumentException>(() =>
                prototype.Compile(new BlueprintCompileRequest(Container) { BaseLayers = [derived] })
            );
        }

        [Fact]
        public void Compile_AppliesInheritedSlotWhenDerivedHasNotResolvedIt()
        {
            var basePrototype = GetPrototype<TestSubject>(Container, BasePrototypeId);
            basePrototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            basePrototype.Property(x => x.Text).ValueFactory = _ => "inherited";
            var derivedPrototype = GetPrototype<TestSubject>(
                Container,
                DerivedBaseTypePrototypeId,
                basePrototypeId: BasePrototypeId
            );

            var subject = derivedPrototype.Compile(Container).CreateInstance(Container);

            Assert.Equal("inherited", subject.Text);
        }

        [Fact]
        public void Compile_MergesPropertySlotsAcrossDifferentSubjectTypes()
        {
            var basePrototype = GetPrototype<TestSubject>(Container, BasePrototypeId);
            basePrototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            basePrototype.Property(x => x.Text).ValueFactory = _ => "base";

            var derivedPrototype = GetPrototype<DerivedTestSubject>(
                Container,
                DerivedTypePrototypeId,
                basePrototypeId: BasePrototypeId
            );
            derivedPrototype.Property(x => x.Text).Configure((value, _) => value + "-derived");

            var subject = derivedPrototype.Compile(Container).CreateInstance(Container);

            Assert.IsType<DerivedTestSubject>(subject);
            Assert.Equal("base-derived", subject.Text);
        }

        [Fact]
        public void Compile_MergesSetConfigureAndClearFromBaseToDerived()
        {
            var root = GetPrototype<TestSubject>(Container, BasePrototypeId);
            root.Property(x => x.RequiredText).ValueFactory = _ => "required";
            root.Property(x => x.Text).ValueFactory = _ => "root";
            root.Property(x => x.Text).Configure((value, _) => value + "-configured");

            var middle = GetPrototype<TestSubject>(
                Container,
                DerivedBaseTypePrototypeId,
                basePrototypeId: BasePrototypeId
            );
            middle.Property(x => x.Text).ValueFactory = _ => "middle";
            middle.Property(x => x.Text).Configure((value, _) => value + "-configured");

            var derived = GetPrototype<DerivedTestSubject>(
                Container,
                DerivedTypePrototypeId,
                basePrototypeId: DerivedBaseTypePrototypeId
            );
            var cleared = derived.Property(x => x.Text);
            cleared.ValueFactory = _ => "discarded";
            cleared.Clear();
            derived.Property(x => x.Text).Configure((value, _) => value + "-derived");

            var subject = derived.Compile(Container).CreateInstance(Container);

            Assert.Equal("middle-configured-derived", subject.Text);
        }

        [Fact]
        public void Compile_HandlesRequiredNullableValueTypeDefaultConstructibleAndNonPublicSetterProperties()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            prototype.Property(x => x.NullableText).ValueFactory = _ => null;
            prototype.Property(x => x.Count).Configure((value, _) => value + 4);
            prototype.Property(x => x.Options).ValueFactory = _ => new Options();
            prototype.Property(x => x.Options).Properties.Property(x => x.Value).ValueFactory = _ => 7;
            prototype.Property(x => x.Hidden).ValueFactory = _ => "hidden";

            var subject = prototype.Compile(Container).CreateInstance(Container);

            Assert.Equal("required", subject.RequiredText);
            Assert.Null(subject.NullableText);
            Assert.Equal(4, subject.Count);
            Assert.Equal(7, subject.Options.Value);
            Assert.Equal("hidden", subject.Hidden);
        }

        [Fact]
        public void Compile_AddsParametersBeforeCreation()
        {
            var prototype = GetPrototype<ParameterizedTestSubject>(Container, OwnPrototypeId);
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            prototype.Config.GetConfig<ParametersPrototypeConfig>(ParametersPrototypeConfig.SlotName)!["ctor"]!
                .Config
                .ValueFactory = _ => new Autofac.NamedParameter("ctorText", "from-parameter");

            var subject = (ParameterizedTestSubject)prototype.Compile(Container).CreateInstance(Container);

            Assert.Equal("from-parameter", subject.CtorText);
        }

        [Fact]
        public void Extensions_ProvideInheritanceChecks()
        {
            // valid: a prototype extends itself and its base prototypes
            var prototype = GetPrototype<TestSubject>(Container, BasePrototypeId);
            var derivedPrototype = GetPrototype<DerivedTestSubject>(
                Container,
                DerivedTypePrototypeId,
                basePrototypeId: BasePrototypeId
            );

            Assert.True(derivedPrototype.Extends(derivedPrototype));
            Assert.True(derivedPrototype.Extends(prototype));
            Assert.False(prototype.Extends(derivedPrototype));
        }

        [Fact]
        public void Extensions_ProvideDirectPropertyAccessors()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);

            // valid: extensions provide a shortcut
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            Assert.Equal(typeof(int), prototype.Properties.Property(nameof(TestSubject.Count)).ValueType);

            // invalid: extensions throw if the property is not configurable or does not exist
            Assert.Throws<ArgumentException>(() => prototype.Property(x => x.NonConfigurable));
            Assert.Throws<ArgumentException>(() => prototype.Properties.Property("unknown"));
        }

        [Fact]
        public void Properties_HonorConfigurableAttributeOnInterfaceMembers()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);

            // invalid: IPrototypeSubject.Prototype is [Configurable(false)], so its implementation is not configurable
            Assert.DoesNotContain(
                PrototypePropertiesConfig<TestSubject>.GetPropertyIdentifier(nameof(TestSubject.Prototype)),
                prototype.Properties.Keys
            );
            Assert.Throws<ArgumentException>(() => prototype.Property(x => x.Prototype));
        }

        [Fact]
        public void Properties_ApplyInMemberNameOrderRegardlessOfAccessOrder()
        {
            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            var applied = new System.Collections.Generic.List<string>();

            // accessed in reverse ordinal order
            prototype
                .Property(x => x.Text)
                .Configure(
                    (value, _) =>
                    {
                        applied.Add(nameof(TestSubject.Text));
                        return value;
                    }
                );
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
            prototype
                .Property(x => x.Count)
                .Configure(
                    (value, _) =>
                    {
                        applied.Add(nameof(TestSubject.Count));
                        return value;
                    }
                );

            prototype.Compile(Container).CreateInstance(Container);

            Assert.Equal([nameof(TestSubject.Count), nameof(TestSubject.Text)], applied);
        }

        [Fact]
        public void Properties_ClearAndCopyToIncludeNestedConfigs()
        {
            var source = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            source.Property(x => x.Text).ValueFactory = _ => "copied";
            source.Property(x => x.Options).Properties.Property(x => x.Value).ValueFactory = _ => 3;

            // valid: copying carries over top-level and nested property configs
            var target = GetPrototype<TestSubject>(Container, OtherPrototypeId);
            source.Properties.CopyTo(target.Properties);
            Assert.True(target.Property(x => x.Text).HasValue);
            Assert.True(target.Property(x => x.Options).Properties.Property(x => x.Value).HasValue);

            // valid: clearing the properties config clears nested configs too
            source.Properties.Clear();
            Assert.False(source.Property(x => x.Text).HasValue);
            Assert.False(source.Property(x => x.Options).Properties.Property(x => x.Value).HasValue);
        }

        [Fact]
        public void Base_RejectsInheritanceCycles()
        {
            var basePrototype = GetPrototype<TestSubject>(Container, BasePrototypeId);
            var derivedPrototype = GetPrototype<TestSubject>(
                Container,
                DerivedBaseTypePrototypeId,
                basePrototypeId: BasePrototypeId
            );
            var baseConfig = basePrototype.Config.GetConfig<BasePrototypeConfig<TestSubject>>(
                BasePrototypeConfig.SlotName
            )!;

            Assert.Throws<ArgumentException>(() => baseConfig.Base = derivedPrototype);
            Assert.Throws<ArgumentException>(() => baseConfig.Base = basePrototype);
            Assert.Null(basePrototype.Base);
        }

        [Fact]
        public void Registry_RaisesOnPrototypeCreatedHook()
        {
            var created = new System.Collections.Generic.List<IPrototype>();
            using var subscription = Container
                .Resolve<IHook<OnPrototypeCreated>>()
                .Subscribe(
                    (payload, _) =>
                    {
                        created.Add(payload.Prototype);
                        return System.Threading.Tasks.Task.CompletedTask;
                    }
                );

            var prototype = GetPrototype<TestSubject>(Container, OwnPrototypeId);
            GetPrototype<TestSubject>(Container, OwnPrototypeId); // existing: no new event

            Assert.Equal([prototype], created);
        }

        internal static PrototypeRegistry<TestSubject> GetRegistry(ILifetimeScope scope) =>
            (PrototypeRegistry<TestSubject>)scope.Resolve<IPrototypeRegistry<TestSubject>>();

        internal static IPrototype<TSubject> GetPrototype<TSubject>(
            ILifetimeScope scope,
            Symbol id,
            Maybe<bool> isAbstract = default,
            Maybe<Symbol> basePrototypeId = default
        )
            where TSubject : TestSubject
        {
            return GetRegistry(scope).Configure<TSubject>(id, isAbstract, basePrototypeId);
        }
    }

    public class RegistrationTests
    {
        [Fact]
        public void PrototypeModule_RejectsInvalidPrototypeImplType()
        {
            Assert.Throws<ArgumentException>(() => new PrototypeModule<TestSubject> { PrototypeImpl = typeof(string) });
            Assert.Throws<ArgumentException>(() =>
                new PrototypeModule<TestSubject> { PrototypeImpl = typeof(BadPrototypeImpl<,>) }
            );
            Assert.Throws<ArgumentException>(() =>
                new PrototypeModule<TestSubject> { PrototypeImpl = typeof(DerivedPrototype<>) }
            );

            // should be valid:
            _ = new PrototypeModule<TestSubject> { PrototypeImpl = typeof(Prototype<>) };
            _ = new PrototypeModule<DerivedTestSubject> { PrototypeImpl = typeof(DerivedPrototype<>) };
        }

        private abstract class BadPrototypeImpl<T, U>(Identifier name, PrototypeConfigSlotCatalog catalog)
            : Prototype<T>(name, catalog)
            where T : class, IPrototypeSubject { }
    }

    public class Fixture() : PhaseFixture<SimLynxTestApp, DesignPhase>(options: new() { ShouldRunPhase = false })
    {
        protected override void ConfigureContainer(ContainerBuilder builder)
        {
            base.ConfigureContainer(builder);

            builder.RegisterModule(new PrototypeModule<TestSubject>());
        }
    }

    internal class TestSubject : IPrototypeSubject
    {
        public required IPrototype Prototype { get; init; }
        public required string RequiredText { get; init; }
        public string? NullableText { get; set; } = "initial";
        public int Count { get; set; }
        public Options Options { get; set; } = null!;

        [Configurable]
        public string Hidden { get; private set; } = "initial";

        public string Text { get; set; } = "initial";

        [Configurable(false)]
        public int NonConfigurable { get; set; } = 0;
    }

    internal class DerivedTestSubject : TestSubject;

    internal class ParameterizedTestSubject(string ctorText) : TestSubject
    {
        [Configurable(false)]
        public string CtorText { get; } = ctorText;
    }

    private sealed class UnusedTestSubject : IPrototypeSubject
    {
        public IPrototype Prototype => null!;
    }

    private class DerivedPrototype<T>(Identifier name, PrototypeConfigSlotCatalog catalog) : Prototype<T>(name, catalog)
        where T : DerivedTestSubject { }

    internal sealed class Options
    {
        public int Value { get; set; }
    }
}
