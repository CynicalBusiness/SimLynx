using System;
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
    public IReadOnlyTypedDictionary<IBlueprintContext> Context { get; init; } =
        TypedDictionary<IBlueprintContext>.Readonly.Empty;
}
