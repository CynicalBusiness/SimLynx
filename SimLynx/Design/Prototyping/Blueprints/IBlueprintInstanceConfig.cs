using Autofac;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     A mutable draft of options for a blueprint instance.
/// </summary>
public interface IBlueprintInstanceConfig : IBlueprintOptions
{
    /// <inheritdoc cref="IBlueprintOptions.Context"/>
    public new ITypedDictionary<IBlueprintContext?> Context { get; }

    IReadOnlyTypedDictionary<IBlueprintContext?> IBlueprintOptions.Context => Context;

    /// <summary>
    ///     The container used to resolve dependencies for the subject being created.
    /// </summary>
    public IComponentContext Container { get; }
}
