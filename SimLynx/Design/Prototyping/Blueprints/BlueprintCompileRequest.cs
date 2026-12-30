using System;
using System.Collections.Generic;
using Autofac;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Represents a request to compile a prototype into a blueprint.
/// </summary>
/// <param name="container">
///     The container of the compilation, available to configs through <see cref="IBlueprintBuilder.Container"/> while
///     they apply. It is not retained by the compiled blueprint.
/// </param>
public class BlueprintCompileRequest(IComponentContext container)
{
    /// <summary>
    ///     The container of the compilation.
    /// </summary>
    public IComponentContext Container { get; } = container ?? throw new ArgumentNullException(nameof(container));

    /// <summary>
    ///     Initial (compile-time) context for the blueprint, copied into the draft before any config applies.
    /// </summary>
    /// <remarks>
    ///     Values provided here are visible to configs while they apply and may be refined by them (e.g. by context
    ///     prototypes). Immutable values (such as records) are recommended: mutable values may be modified in place
    ///     by prototypes or blueprints, so callers should pass a clone if that is not intended.
    /// </remarks>
    public IReadOnlyTypedDictionary<IBlueprintContext?> Context { get; init; } =
        TypedDictionary<IBlueprintContext?>.Readonly.Empty;

    /// <summary>
    ///     The level this compilation is nested within, if any; <see langword="null"/> for a top-level compilation.
    /// </summary>
    /// <remarks>
    ///     Becomes the <see cref="PrototypeContext.Owner"/> of the compilation's own level, through which its configs
    ///     can reach up to the builds it is nested within.
    /// </remarks>
    public PrototypeContext? Owner { get; init; }

    /// <summary>
    ///     Prototypes whose configs apply before the compiled prototype's own, oldest first, as if they were additional
    ///     bases of it (each also applies its own base prototypes).
    /// </summary>
    /// <remarks>
    ///     Lets the caller layer configuration which is not part of the prototype's own inheritance chain, such as
    ///     a base entity's configuration of a child component which a derived entity configures further. Each must
    ///     configure a subject assignable from the compiled prototype's subject, and must not be the compiled prototype.
    /// </remarks>
    public IReadOnlyList<IPrototype> BaseLayers { get; init; } = [];
}
