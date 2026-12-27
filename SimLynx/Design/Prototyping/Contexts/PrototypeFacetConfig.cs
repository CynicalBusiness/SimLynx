using System.Collections.Generic;

namespace SimLynx.Design.Prototyping.Contexts;

/// <summary>
/// A type of prototype config which allows configuring a "facet" value which will be placed in the blueprint's
/// context before the subject is created.
/// </summary>
/// <typeparam name="TFacet">The type of the facet value.</typeparam>
/// <param name="slot">The configuration slot associated with this facet.</param>
/// <param name="configCatalog">The catalog of config slots to apply to the facet.</param>
public class PrototypeFacetConfig<TFacet>(IPrototypeConfigSlot slot, PrototypeConfigSlotCatalog configCatalog)
    : ValuePrototypeConfigBase<TFacet>(slot),
        IPrototypeConfigMap<IPrototypeConfigSlot>
{
    public IPrototypeConfigSlot? this[Identifier name] => throw new System.NotImplementedException();

    public IEnumerable<IPrototypeConfigSlot> CurrentSlots => throw new System.NotImplementedException();

    public IEnumerable<Identifier> Keys => throw new System.NotImplementedException();
}
