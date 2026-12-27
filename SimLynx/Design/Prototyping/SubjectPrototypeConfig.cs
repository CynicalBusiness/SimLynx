using System.Collections.Generic;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     A type of prototype config that allows for general configuration of a subject using any config available in a
///     provided <see cref="PrototypeConfigSlotCatalog"/>, such as from the DI container.
/// </summary>
/// <typeparam name="TSubject">The type of the subject being configured.</typeparam>
public class SubjectPrototypeConfig<TSubject>
    : ValuePrototypeConfigBase<TSubject>,
        IPrototypeConfigMap<IPrototypeConfigSlot>
{
    /// <inheritdoc cref="SubjectPrototypeConfig{TSubject}"/>
    /// <param name="slot">The prototype config slot which holds this config.</param>
    /// <param name="catalog">The catalog of available prototype config slots for this config.</param>
    public SubjectPrototypeConfig(IPrototypeConfigSlot slot, PrototypeConfigSlotCatalog catalog)
        : base(slot)
    {
        Slots = new(this, catalog);
    }

    /// <summary>
    /// All slots valid for this prototype from its relevant catalog.
    /// </summary>
    public PrototypeConfigSlotCatalog.SlotMap<TSubject, IPrototypeConfig<TSubject>> Slots { get; }

    /// <inheritdoc/>
    public IPrototypeConfigSlot? this[Identifier name] => Slots.TryGetSlot(name, out var slot) ? slot : null;

    /// <inheritdoc/>
    public IEnumerable<IPrototypeConfigSlot> CurrentSlots => Slots.CurrentSlots;

    /// <inheritdoc/>
    public IEnumerable<Identifier> Keys => Slots.Keys;

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        return Slots.ApplyAllConfigured(builder);
    }
}
