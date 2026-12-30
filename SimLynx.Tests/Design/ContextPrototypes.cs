using System;
using Autofac;
using SimLynx.Core;
using SimLynx.Core.Collections;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Design.Prototyping.Contexts;
using SimLynx.Design.Prototyping.Properties;
using static SimLynx.Tests.Design.Prototyping;

namespace SimLynx.Tests.Design;

public class ContextPrototypes(Prototyping.Fixture fixture) : IClassFixture<Prototyping.Fixture>, IDisposable
{
    private static readonly Symbol BaseId = Symbol.For("ContextBase");
    private static readonly Symbol DerivedId = Symbol.For("ContextDerived");

    private ILifetimeScope Container => fixture.PhaseScope;

    public void Dispose()
    {
        DesignTests.GetRegistry(Container).Clear();
    }

    [Fact]
    public void Compile_CreatesContextValueAtCompileTime()
    {
        var prototype = CreatePrototype(BaseId);
        prototype.Context<Palette>().Property(x => x.Primary).ValueFactory = _ => "red";

        var blueprint = (Blueprint<TestSubject>)prototype.Compile(Container);

        // valid: the value exists in the compiled context...
        Assert.True(blueprint.Context.TryGetValue<Palette>(out var compiled));
        Assert.Equal("red", compiled.Primary);

        // ...and is shared with every instance's context
        Palette? seen = null;
        blueprint.CreateInstance(
            new BlueprintCreateRequest<TestSubject>(Container)
            {
                PostCreateHandlers = [(config, _) => config.Context.TryGetValue(out seen)],
            }
        );
        Assert.Same(compiled, seen);
    }

    [Fact]
    public void Compile_DerivedPrototypeRefinesInheritedContext()
    {
        var basePrototype = CreatePrototype(BaseId);
        basePrototype.Context<Palette>().Property(x => x.Primary).ValueFactory = _ => "red";
        basePrototype.Context<Palette>().Property(x => x.Accent).ValueFactory = _ => "blue";

        var derivedPrototype = CreatePrototype(DerivedId, BaseId);
        derivedPrototype.Context<Palette>().Property(x => x.Accent).ValueFactory = _ => "green";

        var derivedPalette = GetCompiledContext<Palette>(derivedPrototype);
        var basePalette = GetCompiledContext<Palette>(basePrototype);

        // valid: derived keeps inherited configuration and only overrides its own
        Assert.Equal(("red", "green"), (derivedPalette.Primary, derivedPalette.Accent));

        // valid: base compiles independently, with its own value
        Assert.Equal(("red", "blue"), (basePalette.Primary, basePalette.Accent));
        Assert.NotSame(basePalette, derivedPalette);
    }

    [Fact]
    public void Compile_InheritedContextsApplyWhenDerivedHasNone()
    {
        var basePrototype = CreatePrototype(BaseId);
        basePrototype.Context<Palette>().Property(x => x.Primary).ValueFactory = _ => "red";
        var derivedPrototype = CreatePrototype(DerivedId, BaseId);

        Assert.Equal("red", GetCompiledContext<Palette>(derivedPrototype).Primary);
    }

    [Fact]
    public void Compile_RefinesCallerProvidedContext()
    {
        var prototype = CreatePrototype(BaseId);
        prototype.Context<Palette>().Property(x => x.Accent).ValueFactory = _ => "green";

        var provided = new Palette { Primary = "caller" };
        var context = new TypedDictionary<IBlueprintContext?>();
        context.Set(provided);

        var blueprint =
            (Blueprint<TestSubject>)
                prototype.Compile(new BlueprintCompileRequest(Container) { Context = context.AsReadOnly() });

        Assert.True(blueprint.Context.TryGetValue<Palette>(out var compiled));
        Assert.Equal(("caller", "green"), (compiled.Primary, compiled.Accent));

        // mutable values are modified in place (documented behavior)
        Assert.Same(provided, compiled);
    }

    [Fact]
    public void Compile_ResetDiscardsExistingValue()
    {
        var basePrototype = CreatePrototype(BaseId);
        basePrototype.Context<Palette>().Property(x => x.Accent).ValueFactory = _ => "blue";

        var derivedPrototype = CreatePrototype(DerivedId, BaseId);
        // setting a value factory resets the context
        derivedPrototype.Context<Palette>().Config.ValueFactory = _ => new Palette { Primary = "fresh" };

        var context = new TypedDictionary<IBlueprintContext?>();
        context.Set(new Palette { Primary = "caller", Accent = "caller" });
        var blueprint =
            (Blueprint<TestSubject>)
                derivedPrototype.Compile(new BlueprintCompileRequest(Container) { Context = context.AsReadOnly() });

        Assert.True(blueprint.Context.TryGetValue<Palette>(out var compiled));
        Assert.Equal(("fresh", "none"), (compiled.Primary, compiled.Accent));
    }

    [Fact]
    public void Compile_SharedContextBaseAppliesOnce()
    {
        var preset = new Prototype<Palette>("preset", Container.Resolve<PrototypeConfigSlotCatalog>());
        preset.Property(x => x.Primary).ValueFactory = _ => "preset";

        var basePrototype = CreatePrototype(BaseId);
        basePrototype.Context<Palette>().Base = preset;
        basePrototype.Context<Palette>().Property(x => x.Primary).ValueFactory = _ => "base";

        var derivedPrototype = CreatePrototype(DerivedId, BaseId);
        derivedPrototype.Context<Palette>().Base = preset;
        derivedPrototype.Context<Palette>().Property(x => x.Accent).ValueFactory = _ => "derived";

        var palette = GetCompiledContext<Palette>(derivedPrototype);

        // valid: the preset is applied once, first, and does not undo the base's override
        Assert.Equal(("base", "derived"), (palette.Primary, palette.Accent));
    }

    [Fact]
    public void Compile_ContextsResolveInPriorityOrderWithFinalDependencies()
    {
        var basePrototype = CreatePrototype(BaseId);
        // configured first, but lower priority, so it resolves after palette, across the whole chain; a context
        // value's build starts fresh, so it reaches up to the prototype's build for the palette
        basePrototype.Context<Theme>().Config.ValueFactory = context => new Theme
        {
            Name =
                ((IBlueprintInstanceConfig)context!).Context.TryGetValue<PrototypeContext>(out var level)
                && level.Owner!.Context.TryGetValue<Palette>(out var palette)
                    ? $"{palette.Primary}/{palette.Accent}"
                    : "missing",
        };
        basePrototype.Context<Palette>().Property(x => x.Primary).ValueFactory = _ => "red";

        var derivedPrototype = CreatePrototype(DerivedId, BaseId);
        derivedPrototype.Context<Palette>().Property(x => x.Accent).ValueFactory = _ => "green";

        Assert.Equal("red/green", GetCompiledContext<Theme>(derivedPrototype).Name);
    }

    [Fact]
    public void Compile_ContextBuildIsIsolated()
    {
        var marker = new NamedParameter("marker", "parent");
        var prototype = CreatePrototype(BaseId);
        prototype
            .Context<Palette>()
            .Config.Configure(
                (palette, context) =>
                {
                    // the context's own build should not see the parent's injection parameters
                    var parameters = ((IBlueprintInstanceConfig)context!).Parameters;
                    palette.Accent = parameters.Contains(marker) ? "leaked" : "isolated";
                    return palette;
                }
            );

        var context = new TypedDictionary<IBlueprintContext?>();
        context.Set(new InjectionConfig([marker]));
        var blueprint =
            (Blueprint<TestSubject>)
                prototype.Compile(new BlueprintCompileRequest(Container) { Context = context.AsReadOnly() });

        Assert.True(blueprint.Context.TryGetValue<Palette>(out var palette));
        Assert.Equal("isolated", palette.Accent);

        // valid: the parent keeps its own injection config
        Assert.True(blueprint.Context.TryGetValue<InjectionConfig>(out var injection));
        Assert.Contains(marker, injection.Parameters);
    }

    [Fact]
    public void Compile_SupportsImmutableContextsThroughValueConfigurations()
    {
        var prototype = CreatePrototype(BaseId);
        prototype.Context<ImmutablePalette>().Config.Configure((palette, _) => palette with { Primary = "red" });

        Assert.Equal("red", GetCompiledContext<ImmutablePalette>(prototype).Primary);
    }

    [Fact]
    public void ContextNames_RoundTripAndRejectInvalidTypes()
    {
        var name = ContextsPrototypeConfig.GetContextName<Palette>();

        Assert.True(ContextsPrototypeConfig.TryGetContextType(name, out var type));
        Assert.Equal(typeof(Palette), type);

        var contexts = CreatePrototype(BaseId).Contexts;
        Assert.Same(contexts.Get<Palette>(), contexts[name]);
        Assert.Null(contexts[ContextsPrototypeConfig.GetContextName<string>()]);
        Assert.Null(contexts["not a type"]);
    }

    private IPrototype<TestSubject> CreatePrototype(Symbol id, Maybe<Symbol> baseId = default)
    {
        var prototype = DesignTests.GetPrototype<TestSubject>(Container, id, basePrototypeId: baseId);
        if (!baseId.HasValue)
        {
            prototype.Property(x => x.RequiredText).ValueFactory = _ => "required";
        }
        return prototype;
    }

    private TContext GetCompiledContext<TContext>(IPrototype<TestSubject> prototype)
        where TContext : IBlueprintContext
    {
        var blueprint = (Blueprint<TestSubject>)prototype.Compile(Container);
        Assert.True(blueprint.Context.TryGetValue<TContext>(out var value));
        return value;
    }

    internal sealed class Palette : IBlueprintContext, IPrototypeSubject
    {
        public string Primary { get; set; } = "none";
        public string Accent { get; set; } = "none";
    }

    [ContextPriority(Priorities.Low)]
    internal sealed class Theme : IBlueprintContext, IPrototypeSubject
    {
        public string Name { get; set; } = "none";
    }

    internal sealed record class ImmutablePalette : IBlueprintContext, IPrototypeSubject
    {
        [Configurable(false)]
        public string Primary { get; init; } = "none";
    }
}
