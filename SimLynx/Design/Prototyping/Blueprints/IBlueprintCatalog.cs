using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     A catalog of blueprints.
/// </summary>
public interface IBlueprintCatalog : IReadOnlyDictionary<Identifier, IBlueprint> { }

/// <summary>
///     A catalog of blueprints for creating <typeparamref name="TSubject"/> subjects.
/// </summary>
/// <typeparam name="TSubject">The type of the subject blueprints in this catalog will create.</typeparam>
public interface IBlueprintCatalog<TSubject> : IBlueprintCatalog
{
    /// <summary>
    ///    Gets the blueprint for the given prototype <paramref name="id"/>.
    /// </summary>
    /// <inheritdoc cref="IReadOnlyDictionary{Identifier,IBlueprint}.this[Identifier]"/>
    public new IBlueprint<TSubject> this[Identifier id] { get; }

    IBlueprint IReadOnlyDictionary<Identifier, IBlueprint>.this[Identifier key] => this[key];

    /// <summary>
    ///     Tries to get the blueprint for the given prototype <paramref name="id"/>.
    /// </summary>
    /// <inheritdoc cref="IReadOnlyDictionary{Identifier,IBlueprint}.TryGetValue"/>
    public bool TryGet(Identifier id, [MaybeNullWhen(false)] out IBlueprint<TSubject> blueprint);

    bool IReadOnlyDictionary<Identifier, IBlueprint>.TryGetValue(
        Identifier key,
        [MaybeNullWhen(false)] out IBlueprint value
    )
    {
        if (TryGet(key, out var blueprint))
        {
            value = blueprint;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    ///     The blueprints in this catalog.
    /// </summary>
    /// <inheritdoc cref="IReadOnlyDictionary{Identifier,IBlueprint}.Values"/>
    public new IEnumerable<IBlueprint<TSubject>> Values { get; }
    IEnumerable<IBlueprint> IReadOnlyDictionary<Identifier, IBlueprint>.Values => Values;
}
