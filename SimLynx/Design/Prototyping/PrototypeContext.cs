using System;
using Autofac;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Context for a prototype.
/// </summary>
public readonly record struct PrototypeContext : IBlueprintContext
{
    /// <summary>
    ///     The general type key for <see cref="PrototypeContext"/>.
    /// </summary>
    /// <remarks>
    ///     A property rather than a static field: a static field of a generic struct instantiated over its containing
    ///     struct fails to load on older runtimes (TypeLoadException).
    /// </remarks>
    public static TypeKey<PrototypeContext> ContextKey => TypeKey.Of<PrototypeContext>();

    /// <summary>
    ///     Applies the configuration necessary to apply this context as an injection parameter to a blueprint builder.
    /// </summary>
    /// <typeparam name="TSubject">The type of the subject being built.</typeparam>
    /// <param name="builder">The blueprint builder to configure.</param>
    public static void Apply<TSubject>(IBlueprintBuilder<TSubject> builder)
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
    ///     <paramref name="builder"/>, creating a new context if none exists and ensuring that the context is applied
    ///     as an injection parameter to the builder.
    /// </summary>
    /// <typeparam name="TSubject">The type of the subject being built.</typeparam>
    /// <param name="builder">The blueprint builder to configure.</param>
    /// <param name="contextUpdater">A function that updates the current context.</param>
    public static void Apply<TSubject>(
        IBlueprintBuilder<TSubject> builder,
        Func<PrototypeContext, PrototypeContext> contextUpdater
    )
    {
        if (!builder.Context.TryGetValue(out var ctx, ContextKey))
        {
            Apply(builder);
        }

        builder.Context.Set(contextUpdater(ctx), ContextKey);
    }

    /// <summary>
    ///     The base prototype which most immediately configured this object, if any.
    /// </summary>
    public IPrototype? Base { get; init; }

    /// <summary>
    ///     The root prototype
    /// </summary>
    public IPrototype? Root { get; init; }
}
