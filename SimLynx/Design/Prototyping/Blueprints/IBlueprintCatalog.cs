using System.Collections.Generic;
using System.Linq;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     A catalog of blueprints.
/// </summary>
public interface IBlueprintCatalog : IReadOnlyDictionary<Identifier, IBlueprint> { }

/// <summary>
///     A catalog of blueprints for creating <typeparamref name="TSubject"/> subjects.
/// </summary>
/// <typeparam name="TSubject">The type of the subject blueprints in this catalog will create.</typeparam>
public interface IBlueprintCatalog<TSubject> : IBlueprintCatalog, IReadOnlyDictionary<Identifier, IBlueprint<TSubject>>
{
    IBlueprint IReadOnlyDictionary<Identifier, IBlueprint>.this[Identifier id] =>
        ((IReadOnlyDictionary<Identifier, IBlueprint<TSubject>>)this)[id];

    bool IReadOnlyDictionary<Identifier, IBlueprint>.TryGetValue(Identifier key, out IBlueprint value)
    {
        if (((IReadOnlyDictionary<Identifier, IBlueprint<TSubject>>)this).TryGetValue(key, out var blueprint))
        {
            value = blueprint;
            return true;
        }

        value = null!;
        return false;
    }

    IEnumerator<KeyValuePair<Identifier, IBlueprint>> IEnumerable<
        KeyValuePair<Identifier, IBlueprint>
    >.GetEnumerator() =>
        ((IReadOnlyDictionary<Identifier, IBlueprint<TSubject>>)this)
            .Select(kvp => new KeyValuePair<Identifier, IBlueprint>(kvp.Key, kvp.Value))
            .GetEnumerator();

    IEnumerable<IBlueprint> IReadOnlyDictionary<Identifier, IBlueprint>.Values =>
        ((IReadOnlyDictionary<Identifier, IBlueprint<TSubject>>)this).Values.Cast<IBlueprint>();
}
