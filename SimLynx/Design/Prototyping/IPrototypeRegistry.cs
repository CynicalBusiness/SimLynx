using System.Collections.Generic;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Registry of prototypes.
/// </summary>
public interface IPrototypeRegistry
{
    /// <summary>
    ///     Gets the tag associated with this registry.
    /// </summary>
    public Symbol Tag { get; }

    /// <summary>
    ///     Compiles this registry into a catalog of blueprints for each prototype within.
    /// </summary>
    /// <returns>The catalog of blueprints compiled from this registry.</returns>
    public IBlueprintCatalog Compile();
}

/// <summary>
/// Registry of prototypes which have at least <typeparamref name="TSubject"/> subjects.
/// </summary>
/// <typeparam name="TSubject"></typeparam>
public interface IPrototypeRegistry<TSubject> : IPrototypeRegistry, IReadOnlyDictionary<Symbol, IPrototype<TSubject>>
{
    /// <inheritdoc cref="IPrototypeRegistry.Compile"/>
    public new IBlueprintCatalog<TSubject> Compile();

    IBlueprintCatalog IPrototypeRegistry.Compile() => Compile();
}
