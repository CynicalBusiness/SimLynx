using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Read-only catalog of blueprints for <typeparamref name="TBaseSubject"/> blueprints.
/// </summary>
/// <typeparam name="TBaseSubject">The base subject type.</typeparam>
/// <param name="blueprints">The collection of blueprints to include in the catalog.</param>
public class BlueprintCatalog<TBaseSubject>(IEnumerable<IBlueprint<TBaseSubject>> blueprints)
    : IBlueprintCatalog<TBaseSubject>
{
    private readonly Dictionary<Identifier, IBlueprint<TBaseSubject>> _blueprints = blueprints.ToDictionary(b =>
        b.Prototype.Name
    );

    /// <inheritdoc/>
    public IBlueprint<TBaseSubject> this[Identifier id] => _blueprints[id];

    /// <inheritdoc/>
    public IEnumerable<Identifier> Keys => _blueprints.Keys;

    /// <inheritdoc/>
    public IEnumerable<IBlueprint<TBaseSubject>> Values => _blueprints.Values;

    /// <inheritdoc/>
    public int Count => _blueprints.Count;

    /// <summary>
    ///     Determines whether this catalog contains a blueprint for the given prototype <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The ID of the relevant prototype.</param>
    /// <returns><see langword="true"/> if the blueprint exists; otherwise, <see langword="false"/>.</returns>
    public bool ContainsKey(Identifier id) => _blueprints.ContainsKey(id);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<Identifier, IBlueprint>> GetEnumerator() =>
        _blueprints.Select(kvp => new KeyValuePair<Identifier, IBlueprint>(kvp.Key, kvp.Value)).GetEnumerator();

    /// <inheritdoc/>
    public bool TryGet(Identifier id, [MaybeNullWhen(false)] out IBlueprint<TBaseSubject> blueprint)
    {
        return _blueprints.TryGetValue(id, out blueprint);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
