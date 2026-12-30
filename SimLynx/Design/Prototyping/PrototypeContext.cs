using System;
using Autofac;
using SimLynx.Core.Collections;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Context for a prototype: describes one level of a blueprint build, i.e. which prototype is being built, and
///     within which other build (if any) it is nested.
/// </summary>
/// <remarks>
///     <para>
///     Every compilation begins a new level. A nested build (such as a context value, or a child component of an
///     entity) starts with a fresh blueprint context of its own, but can reach up to the levels it is nested within
///     through <see cref="Owner"/> and <see cref="Root"/>, and their <see cref="Context"/>s.
///     </para>
///     <para>
///     The context is also provided as an injection parameter to the subject created by the blueprint.
///     </para>
/// </remarks>
/// <param name="prototype">The prototype whose blueprint is being built at this level.</param>
/// <param name="context">The blueprint context of this level.</param>
public sealed record class PrototypeContext(IPrototype prototype, IReadOnlyTypedDictionary<IBlueprintContext> context)
    : IBlueprintContext
{
    /// <summary>
    ///     The general type key for <see cref="PrototypeContext"/>.
    /// </summary>
    public static TypeKey<PrototypeContext> ContextKey => TypeKey.Of<PrototypeContext>();

    /// <summary>
    ///     Begins a new level for the given <paramref name="builder"/>, replacing any existing prototype context, and
    ///     ensures the context is applied as an injection parameter.
    /// </summary>
    /// <param name="builder">The builder beginning the level.</param>
    /// <param name="owner">The level the new level is nested within, if any.</param>
    /// <returns>The new prototype context.</returns>
    public static PrototypeContext Begin(IBlueprintBuilder builder, PrototypeContext? owner = null)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        if (!builder.Context.ContainsKey(ContextKey))
        {
            Apply(builder);
        }

        var ctx = new PrototypeContext(builder.Prototype, builder.Context) { Owner = owner };
        builder.Context.Set(ctx, ContextKey);
        return ctx;
    }

    /// <summary>
    ///     Begins a new level for the given <paramref name="builder"/>, nested within the level of the
    ///     <paramref name="ownerBuilder"/> (if it has begun one).
    /// </summary>
    /// <param name="builder">The builder beginning the level.</param>
    /// <param name="ownerBuilder">The builder of the build the new level is nested within.</param>
    /// <returns>The new prototype context.</returns>
    /// <seealso cref="Begin(IBlueprintBuilder, PrototypeContext?)"/>
    public static PrototypeContext BeginFrom(IBlueprintBuilder builder, IBlueprintBuilder ownerBuilder)
    {
        ArgumentNullException.ThrowIfNull(ownerBuilder, nameof(ownerBuilder));

        return Begin(builder, ownerBuilder.Context.TryGetValue(out var owner, ContextKey) ? owner : null);
    }

    /// <summary>
    ///     Applies the configuration necessary to apply this context as an injection parameter to a blueprint builder.
    /// </summary>
    /// <param name="builder">The blueprint builder to configure.</param>
    public static void Apply(IBlueprintBuilder builder)
    {
        builder.ConfigurePreCreate(
            (config) =>
            {
                if (config.Context.TryGetValue(out var context, ContextKey))
                {
                    config.AddParameters(TypedParameter.From(context));
                }
            }
        );
    }

    /// <summary>
    ///     Applies the given context (using the provided <paramref name="contextUpdater"/>) to the given
    ///     <paramref name="builder"/>, beginning a new (top-level) level if none exists and ensuring that the context is
    ///     applied as an injection parameter to the builder.
    /// </summary>
    /// <param name="builder">The blueprint builder to configure.</param>
    /// <param name="contextUpdater">A function that updates the current context.</param>
    public static void Apply(IBlueprintBuilder builder, Func<PrototypeContext, PrototypeContext> contextUpdater)
    {
        ArgumentNullException.ThrowIfNull(contextUpdater, nameof(contextUpdater));

        var ctx = builder.Context.TryGetValue(out var existing, ContextKey) ? existing : Begin(builder);
        builder.Context.Set(contextUpdater(ctx), ContextKey);
    }

    /// <summary>
    ///     The prototype whose blueprint is being built at this level.
    /// </summary>
    public IPrototype Prototype { get; init; } = prototype ?? throw new ArgumentNullException(nameof(prototype));

    /// <summary>
    ///     The blueprint context of this level.
    /// </summary>
    /// <remarks>
    ///     Allows nested levels to reach up to the context of the levels they are nested within. It is read-only here:
    ///     only the builder of a level modifies its context.
    /// </remarks>
    public IReadOnlyTypedDictionary<IBlueprintContext> Context { get; init; } =
        context ?? throw new ArgumentNullException(nameof(context));

    /// <summary>
    ///     The base prototype which most immediately configured this object, if any.
    /// </summary>
    public IPrototype? Base { get; init; }

    /// <summary>
    ///     The level this level is nested within (the next level up), or <see langword="null"/> at the top level.
    /// </summary>
    public PrototypeContext? Owner { get; init; }

    /// <summary>
    ///     The top level, which this level is (transitively) nested within; the top level itself if not nested.
    /// </summary>
    public PrototypeContext Root => Owner?.Root ?? this;

    /// <summary>
    ///     Whether this is the top level, i.e. not nested within another.
    /// </summary>
    public bool IsRoot => Owner is null;
}
