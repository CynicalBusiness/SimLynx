using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using Autofac;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Properties;

/// <summary>
/// Static helpers for working with prototype property configs.
/// </summary>
public static class PrototypePropertiesConfig
{
    /// <summary>
    /// The preferred slot ID for property configs.
    /// </summary>
    public static Identifier SlotName { get; } = "properties";

    /// <summary>
    /// Type key used to store cached configurable properties for subject types.
    /// </summary>
    public static TypeId<IReadOnlyDictionary<string, MemberInfo>> ConfigurablePropertiesKey { get; } = new(SlotName);
}

/// <summary>
/// Config slot for property configs, which configure properties of a subject type via reflection.
/// </summary>
/// <typeparam name="TSubject">The subject whose properties are being configured.</typeparam>
public class PrototypePropertiesConfig<TSubject>
    : PrototypeConfigBase<TSubject>,
        IPrototypeConfigMap<PrototypePropertySlot<TSubject>>
{
    /// <inheritdoc cref="PrototypePropertiesConfig{TSubject}"/>
    /// <param name="slot">The parent slot for this config.</param>
    /// <param name="subjectMetaType">The meta type of the subject.</param>
    /// <param name="container">The Autofac container used to resolve property configs.</param>
    public PrototypePropertiesConfig(
        IPrototypeConfigSlot slot,
        IMetaType<TSubject> subjectMetaType,
        IComponentContext container
    )
        : base(slot)
    {
        Slots = new(this, subjectMetaType, container);
    }

    /// <summary>
    /// Map of slots available for this subject type.
    /// </summary>
    public SlotMap Slots { get; }

    /// <inheritdoc/>
    public PrototypePropertySlot<TSubject>? this[Identifier name] =>
        Slots.TryGetSlot(name, out var slot) ? slot : null;

    /// <inheritdoc/>
    public IEnumerable<Identifier> Keys => Slots.Keys;

    /// <inheritdoc/>
    public IEnumerable<PrototypePropertySlot<TSubject>> CurrentSlots => Slots.CurrentSlots;

    /// <summary>
    /// Attempts to extract a property name from the given <paramref name="identifier"/>. Returns true only if the identifier
    /// is unqualified and its specifier is a named symbol.
    /// </summary>
    /// <param name="identifier">The identifier to extract the property name from.</param>
    /// <param name="propertyName">The extracted property name, if successful.</param>
    /// <returns>True if the property name was successfully extracted; otherwise, false.</returns>
    public static bool TryExtractPropertyName(Identifier identifier, [NotNullWhen(true)] out string? propertyName)
    {
        if (identifier.IsQualified || !identifier.Specifier.IsNamed)
        {
            // only unqualified named identifiers will map
            propertyName = null;
            return false;
        }

        propertyName = identifier.Specifier.Description;
        return true;
    }

    /// <summary>
    /// Gets an identifier for a property with the given <paramref name="propertyName"/>.
    /// </summary>
    /// <param name="propertyName">The name of the property.</param>
    /// <returns>The identifier for the property.</returns>
    public static Identifier GetPropertyIdentifier(string propertyName)
    {
        return new(propertyName);
    }

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        return Slots.ApplyAllConfigured(builder);
    }

    /// <inheritdoc/>
    public override void Clear()
    {
        base.Clear();
        foreach (var slot in Slots.ConfiguredSlots)
        {
            slot.Config.Clear();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Each configured property config is copied to the config of the same name in <paramref name="other"/>, if it is
    /// a properties config with a slot for that property.
    /// </remarks>
    public override void CopyTo(IPrototypeConfig other)
    {
        base.CopyTo(other);
        if (other is not IPrototypeConfigMap otherMap)
        {
            return;
        }

        foreach (var slot in Slots.ConfiguredSlots)
        {
            if (otherMap[slot.Name] is { } otherSlot)
            {
                slot.Config.CopyTo(otherSlot.Config);
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Only validates property configs which exist: a required member with no config at all is not detected here,
    /// as a base prototype may provide it.
    /// </remarks>
    public override void Validate()
    {
        base.Validate();
        foreach (var slot in Slots.ConfiguredSlots)
        {
            slot.Config.Validate();
        }
    }

    /// <summary>
    /// Slot map which retrieves slots for configurable properties/fields.
    /// </summary>
    /// <remarks>
    /// Configured slots apply in ordinal order of member name, so compilation does not depend on the order in which
    /// property configs were first accessed.
    /// </remarks>
    /// <param name="parent">The parent property config.</param>
    /// <param name="subjectMetaType">The meta type of the subject.</param>
    /// <param name="container">The Autofac container used to resolve property configs.</param>
    public class SlotMap(IPrototypeConfig parent, IMetaType<TSubject> subjectMetaType, IComponentContext container)
        : PrototypeConfigSlotMapBase<PrototypePropertySlot<TSubject>>
    {
        /// <inheritdoc/>
        public override IEnumerable<Identifier> Keys =>
            subjectMetaType.ConfigurableMembers.Keys.Select(name => new Identifier(Symbol.For(name)));

        /// <inheritdoc/>
        protected override bool TryCreateSlot(
            Identifier name,
            [MaybeNullWhen(false)] out PrototypePropertySlot<TSubject> slot
        )
        {
            if (
                !TryExtractPropertyName(name, out var propertyName)
                || !subjectMetaType.ConfigurableMembers.TryGetValue(propertyName, out var member)
            )
            {
                slot = null;
                return false;
            }

            slot = new PrototypePropertySlot<TSubject>(member, parent, container);
            return true;
        }

        /// <inheritdoc/>
        protected override IEnumerable<PrototypePropertySlot<TSubject>> OrderForApply(
            IEnumerable<PrototypePropertySlot<TSubject>> slots
        ) => slots.OrderBy(slot => slot.Member.Name, StringComparer.Ordinal);
    }
}
