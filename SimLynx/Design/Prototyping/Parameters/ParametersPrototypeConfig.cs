using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Parameters;

/// <summary>
/// A prototype config which configures a set of Autofac injection parameters via <see cref="ParameterPrototypeConfig"/>.
/// </summary>
public class ParametersPrototypeConfig
    : PrototypeConfigBase,
        IPrototypeConfigMap<IPrototypeConfigSlot<ParameterPrototypeConfig>>
{
    /// <summary>
    /// The common slot key for parameter configs.
    /// </summary>
    public static readonly TypeId<ParametersPrototypeConfig> SlotKey = new("parameters");

    /// <summary>
    /// The common slot name for parameter configs.
    /// </summary>
    public static Identifier SlotName => SlotKey.Id;

    private readonly SlotMap slots;

    /// <inheritdoc cref="ParametersPrototypeConfig"/>
    /// <param name="slot">The slot to attach this config to</param>
    public ParametersPrototypeConfig(IPrototypeConfigSlot slot)
        : base(slot)
    {
        slots = new(this);
    }

    /// <inheritdoc/>
    public IPrototypeConfigSlot<ParameterPrototypeConfig>? this[Identifier name] => slots[name];

    /// <inheritdoc/>
    public IEnumerable<IPrototypeConfigSlot<ParameterPrototypeConfig>> CurrentSlots => slots.CurrentSlots;

    /// <inheritdoc/>
    public IEnumerable<Identifier> Keys => slots.Keys;

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        return slots.ApplyAllConfigured(builder);
    }

    private class SlotMap(IPrototypeConfig parent)
        : PrototypeConfigSlotMapBase<IPrototypeConfigSlot<ParameterPrototypeConfig>>
    {
        public override IEnumerable<Identifier> Keys => [];

        protected override bool TryCreateSlot(
            Identifier name,
            [MaybeNullWhen(false)] out IPrototypeConfigSlot<ParameterPrototypeConfig> slot
        )
        {
            slot = new Slot(name, parent);
            return true;
        }

        private class Slot(Identifier name, IPrototypeConfig parent)
            : PrototypeConfigSlotBase<ParameterPrototypeConfig>(name, parent)
        {
            protected override ParameterPrototypeConfig CreateConfig()
            {
                return new ParameterPrototypeConfig(this);
            }
        }
    }
}
