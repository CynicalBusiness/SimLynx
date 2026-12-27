using System.Collections.Generic;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     A config that configures via a mapping of configs, keyed by their <see cref="IPrototypeConfig.Name"/>.
/// </summary>
public interface IPrototypeConfigMap : IPrototypeConfig
{
    // ? not actually an IDictionary/IReadOnlyDictionary because of variance (or the lack thereof)
    // we want to be able to have config type be covariant for later implementations.
    // IEnumerable is in a similar boat: it *is* covariant, but that causes issues with interfaces unifying.
    // so we don't have a very dictionary-like interface here as a result

    /// <summary>
    ///     Gets the config slot for the given <paramref name="name"/>, if any.
    /// </summary>
    /// <remarks>
    ///     A config <em>slot</em> acts somewhat like a "lazy" for a config, allowing getting information about a config
    ///     without actually having to create it, if creation is not needed, but still <em>can</em> create it if desired.
    ///     <br/>
    ///     The existence of a config slot implies a config *can* exist for the given name, but not necessarily that it
    ///     does yet. If a slot does not exist for a name, a config for that name cannot exist in this map.
    ///     <br/>
    ///     The exact meaning and stability of config slots is implementation-defined, so slots should be treated as
    ///     unstable and should <em>not</em> be stored.
    /// </remarks>
    /// <param name="name">The name of the slot.</param>
    public IPrototypeConfigSlot? this[Identifier name] { get; }

    /// <summary>
    ///     All keys who are valid for slots in this map, whether or not they have a config/slot defined.
    /// </summary>
    public IEnumerable<Identifier> Keys { get; }

    /// <summary>
    ///     Gets currently-defined slots in this map, which may only be a subset of those defined by <see cref="Keys"/>.
    /// </summary>
    public IEnumerable<IPrototypeConfigSlot> CurrentSlots { get; }
}

/// <summary>
/// A config that acts as a mapping of <typeparamref name="TSlot"/> slots keyed by their
/// <see cref="IPrototypeConfig.Name"/>.
/// </summary>
/// <typeparam name="TSlot">The type of slot this mapping holds.</typeparam>
public interface IPrototypeConfigMap<out TSlot> : IPrototypeConfigMap
    where TSlot : class, IPrototypeConfigSlot
{
    /// <inheritdoc cref="IPrototypeConfigMap.this[Identifier]"/>
    public new TSlot? this[Identifier name] { get; }

    IPrototypeConfigSlot? IPrototypeConfigMap.this[Identifier name] => this[name];

    /// <inheritdoc cref="IPrototypeConfigMap.CurrentSlots"/>
    public new IEnumerable<TSlot> CurrentSlots { get; }

    IEnumerable<IPrototypeConfigSlot> IPrototypeConfigMap.CurrentSlots => CurrentSlots;
}

/// <summary>
///     A <typeparamref name="TSubject"/> config that configures via a mapping of <typeparamref name="TSlot"/> slots,
///     keyed by their <see cref="IPrototypeConfig.Name"/>.
/// </summary>
/// <typeparam name="TSubject">The type of the prototype subject.</typeparam>
/// <typeparam name="TSlot">The type of configuration this mapping holds.</typeparam>
public interface IPrototypeConfigMap<out TSlot, in TSubject> : IPrototypeConfigMap<TSlot>, IPrototypeConfig<TSubject>
    where TSlot : class, IPrototypeConfigSlot { }
