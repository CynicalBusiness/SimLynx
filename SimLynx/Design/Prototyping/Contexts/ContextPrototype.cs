using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Autofac;
using SimLynx.Core.Collections;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Contexts;

/// <summary>
///     A prototype for a blueprint context value, held by a <see cref="ContextsPrototypeConfig"/>.
/// </summary>
public interface IContextPrototype : IPrototype
{
    /// <summary>
    ///     The type of the context value this prototype configures, which is also its key in the blueprint context.
    /// </summary>
    public Type ContextType { get; }

    /// <summary>
    ///     Priority of this context type relative to other context types, see <see cref="ContextPriorityAttribute"/>.
    /// </summary>
    public sbyte Priority { get; }

    /// <summary>
    ///     Applies this context prototype (and its own base chain) to the context value in the given
    ///     <paramref name="builder"/>'s context, creating the value if it does not exist yet.
    /// </summary>
    /// <remarks>
    ///     Members of the chain that were already applied to this builder (e.g. a shared base, or through another
    ///     layer of the subject prototype's inheritance) are skipped, so each prototype applies at most once.
    /// </remarks>
    /// <param name="builder">The builder of the compilation whose context receives the value.</param>
    /// <returns><see langword="true"/> if anything was applied; otherwise, <see langword="false"/>.</returns>
    public bool ApplyTo(IBlueprintBuilder builder);
}

/// <summary>
///     A prototype which configures a <typeparamref name="TContext"/> value in the blueprint context of another
///     prototype's compilation. See <see cref="ContextsPrototypeConfig"/> for how and when it applies.
/// </summary>
/// <remarks>
///     A context prototype is a full prototype of its context type: it has the usual catalog configs (properties,
///     parameters, etc.) and may have a <see cref="IPrototype.Base"/> of its own, such as a shared, reusable
///     "preset" prototype of the same (or a base) context type.
///     <br/>
///     The value half of its root config is also used, with the context value's build
///     <see cref="IBlueprintInstanceConfig"/> as the <c>context</c> argument (its
///     <see cref="IBlueprintOptions.Context"/> contains the contexts already resolved, so a context may depend on
///     another):
///     <list type="bullet">
///         <item>
///             Setting <see cref="IValuePrototypeConfig{TValue}.ValueFactory"/> provides the factory used when a new
///             value is created (and, like any reset, discards the existing value).
///         </item>
///         <item>
///             <see cref="IValuePrototypeConfig{TValue}.Configure"/> delegates run after the catalog configs, and may
///             return a different instance, which is useful for immutable contexts (e.g. <c>v =&gt; v with { ... }</c>).
///         </item>
///     </list>
/// </remarks>
/// <typeparam name="TContext">The type of the context value.</typeparam>
/// <param name="name">The name of the prototype; see <see cref="ContextsPrototypeConfig.GetContextName"/>.</param>
/// <param name="configCatalog">The catalog of config slots to use for this prototype.</param>
/// <param name="parent">The <see cref="ContextsPrototypeConfig"/> which holds this prototype.</param>
public class ContextPrototype<TContext>(
    Identifier name,
    PrototypeConfigSlotCatalog configCatalog,
    IPrototypeConfig parent
) : Prototype<TContext>(name, configCatalog, parent), IContextPrototype
    where TContext : class, IPrototypeSubject, IBlueprintContext
{
    /// <inheritdoc/>
    public Type ContextType => typeof(TContext);

    /// <inheritdoc/>
    public sbyte Priority => ContextPriorityAttribute.GetPriority(typeof(TContext));

    /// <inheritdoc/>
    public bool ApplyTo(IBlueprintBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        var applied = builder.Context.TryGetValue<AppliedContextPrototypes>(out var history)
            ? history.Prototypes
            : [];

        // own base chain, oldest first, skipping anything already applied
        var pending = GetChain().Where(prototype => !applied.Contains(prototype)).ToList();
        if (pending.Count == 0)
        {
            return false;
        }

        // a reset discards everything before it, including an existing value, so only the last reset matters
        var lastResetIdx = pending.FindLastIndex(prototype => prototype.Config.IsReset);
        var hasValue = builder.Context.TryGetValue<TContext>(out var value);
        if (lastResetIdx >= 0)
        {
            hasValue = false;
            value = null;
        }

        foreach (var prototype in pending.Skip(Math.Max(lastResetIdx, 0)))
        {
            value = ApplyMember(prototype, hasValue ? value : null, builder);
            hasValue = true;
        }

        builder.Context.Set(value!);
        builder.Context.Set(new AppliedContextPrototypes(applied.Union(pending)));
        return true;
    }

    private IEnumerable<IPrototype> GetChain()
    {
        var chain = new List<IPrototype>();
        var visited = new HashSet<IPrototype>();
        for (IPrototype? current = this; current is not null; current = current.Base)
        {
            if (!visited.Add(current))
            {
                throw new PrototypeCompilationException(this, $"Inheritance cycle detected at {current}.");
            }
            chain.Add(current);
        }

        chain.Reverse();
        return chain;
    }

    private static TContext ApplyMember(IPrototype prototype, TContext? existing, IBlueprintBuilder parentBuilder)
    {
        if (prototype.Config is not ISubjectPrototypeConfig config)
        {
            throw new PrototypeCompilationException(
                prototype,
                $"Context prototype {prototype} must have a root config implementing {nameof(ISubjectPrototypeConfig)}."
            );
        }

        // the context value gets its own, isolated build: its draft context starts with a copy of the parent's
        // context (so it may depend on other, already-resolved contexts), minus entries which describe the parent's
        // own subject, and is discarded once the value is built
        IBlueprintInstanceConfig? buildConfig = null;
        var draft = new Blueprint<TContext>.Draft(
            prototype,
            parentBuilder.Container,
            instanceConfig => existing ?? CreateValue(prototype, config, instanceConfig)
        )
        {
            Context = new TypedDictionary<IBlueprintContext>(parentBuilder.Context),
        };
        foreach (var key in ParentOnlyContexts)
        {
            draft.Context.Remove(key);
        }
        draft.PreCreateHandlers.Add(instanceConfig => buildConfig = instanceConfig);

        config.ApplyLocal(draft);
        var value = draft.Build().CreateInstance(new BlueprintCreateRequest<TContext>(parentBuilder.Container));

        return config.ConfigureValue(value, buildConfig) as TContext
            ?? throw new PrototypeCompilationException(
                prototype,
                $"Value configurations of {prototype} must produce a non-null {typeof(TContext)}."
            );
    }

    // context entries describing the parent's own subject, which must not leak into a context value's build
    private static readonly Type[] ParentOnlyContexts =
    [
        typeof(InjectionConfig),
        typeof(PrototypeContext),
        typeof(AppliedContextPrototypes),
    ];

    private static TContext CreateValue(
        IPrototype prototype,
        ISubjectPrototypeConfig config,
        IBlueprintInstanceConfig instanceConfig
    )
    {
        if (config.TryCreateValue(instanceConfig, out var created))
        {
            return created as TContext
                ?? throw new PrototypeCompilationException(
                    prototype,
                    $"Value factory of {prototype} must produce a non-null {typeof(TContext)}."
                );
        }

        if (instanceConfig.Container.IsRegistered<TContext>())
        {
            // Autofac uses first-match, we want last-match to override
            return instanceConfig.Container.Resolve<TContext>(instanceConfig.Parameters.Reverse());
        }

        if (typeof(TContext).GetConstructor(Type.EmptyTypes) is { } ctor)
        {
            return (TContext)ctor.Invoke([]);
        }

        throw new PrototypeCompilationException(
            prototype,
            $"Cannot create a {typeof(TContext)} context value: it has no value factory, is not registered with the "
                + "container, and has no public parameterless constructor."
        );
    }
}

/// <summary>
///     Compile-time bookkeeping of the context prototypes already applied to a blueprint's context values.
/// </summary>
/// <param name="Prototypes">The prototypes already applied.</param>
public sealed record class AppliedContextPrototypes(ImmutableHashSet<IPrototype> Prototypes) : IBlueprintContext
{
    /// <summary>
    ///     Creates a new record for the given <paramref name="prototypes"/>.
    /// </summary>
    /// <param name="prototypes">The prototypes already applied.</param>
    public AppliedContextPrototypes(IEnumerable<IPrototype> prototypes)
        : this(prototypes.ToImmutableHashSet()) { }
}
