using System.Collections.Generic;
using System.Reflection;

namespace SimLynx.Design.Prototyping.Properties;

/// <summary>
/// Prototype config for a class property.
/// </summary>
/// <remarks>
/// The <c>context</c> argument passed to the value factory and configurations of a property config is the subject
/// instance being configured.
/// </remarks>
public interface IPrototypePropertyConfig
    : IValuePrototypeConfig,
        IPrototypeConfigMap<IPrototypeConfigSlot<IPrototypePropertyConfig>>
{
    /// <summary>
    /// The property information for the target property of this configuration.
    /// </summary>
    public MemberInfo Member { get; }

    /// <summary>
    /// The inner properties config for sub-properties of this config's value, if it is itself configurable.
    /// </summary>
    public IPrototypeConfigMap<IPrototypeConfigSlot<IPrototypePropertyConfig>> Properties { get; }

    IEnumerable<Identifier> IPrototypeConfigMap.Keys => Properties.Keys;

    IPrototypeConfigSlot? IPrototypeConfigMap.this[Identifier name] => Properties[name];

    IPrototypeConfigSlot<IPrototypePropertyConfig>? IPrototypeConfigMap<
        IPrototypeConfigSlot<IPrototypePropertyConfig>
    >.this[Identifier name] => Properties[name];

    IEnumerable<IPrototypeConfigSlot> IPrototypeConfigMap.CurrentSlots => Properties.CurrentSlots;

    IEnumerable<IPrototypeConfigSlot<IPrototypePropertyConfig>> IPrototypeConfigMap<
        IPrototypeConfigSlot<IPrototypePropertyConfig>
    >.CurrentSlots => Properties.CurrentSlots;
}

/// <summary>
/// Config for a configurable property of a <typeparamref name="TSubject"/> subject type.
/// </summary>
/// <typeparam name="TSubject">The type of the subject for which this config is being applied.</typeparam>
public interface IPrototypePropertyConfig<in TSubject> : IPrototypePropertyConfig, IPrototypeConfig<TSubject> { }

/// <summary>
/// Config for a configurable <typeparamref name="TValue"/> property of a <typeparamref name="TSubject"/> subject type.
/// </summary>
/// <typeparam name="TSubject">The type of the subject for which this config is being applied.</typeparam>
/// <typeparam name="TValue">The type of the property.</typeparam>
public interface IPrototypePropertyConfig<in TSubject, TValue>
    : IPrototypePropertyConfig<TSubject>,
        IValuePrototypeConfig<TValue>,
        IPrototypeConfigMap<IPrototypeConfigSlot<IPrototypePropertyConfig<TValue>>>
{
    /// <inheritdoc cref="IPrototypePropertyConfig.Properties"/>
    public new PrototypePropertiesConfig<TValue> Properties { get; }

    IPrototypeConfigMap<IPrototypeConfigSlot<IPrototypePropertyConfig>> IPrototypePropertyConfig.Properties =>
        Properties;

    IEnumerable<Identifier> IPrototypeConfigMap.Keys => Properties.Keys;

    IPrototypeConfigSlot? IPrototypeConfigMap.this[Identifier name] => Properties[name];

    IPrototypeConfigSlot<IPrototypePropertyConfig>? IPrototypeConfigMap<
        IPrototypeConfigSlot<IPrototypePropertyConfig>
    >.this[Identifier name] => Properties[name];

    IPrototypeConfigSlot<IPrototypePropertyConfig<TValue>>? IPrototypeConfigMap<
        IPrototypeConfigSlot<IPrototypePropertyConfig<TValue>>
    >.this[Identifier name] => Properties[name];

    IEnumerable<IPrototypeConfigSlot> IPrototypeConfigMap.CurrentSlots => Properties.CurrentSlots;

    IEnumerable<IPrototypeConfigSlot<IPrototypePropertyConfig>> IPrototypeConfigMap<
        IPrototypeConfigSlot<IPrototypePropertyConfig>
    >.CurrentSlots => Properties.CurrentSlots;

    IEnumerable<IPrototypeConfigSlot<IPrototypePropertyConfig<TValue>>> IPrototypeConfigMap<
        IPrototypeConfigSlot<IPrototypePropertyConfig<TValue>>
    >.CurrentSlots => Properties.CurrentSlots;
}
