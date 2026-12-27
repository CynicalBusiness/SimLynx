using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     A standard base implementation for a map of <typeparamref name="TSlot"/> config slots by name, which lazily
///     creates slots as requested.
/// </summary>
/// <typeparam name="TSlot">The type of the config slot this map holds.</typeparam>
public abstract class PrototypeConfigSlotMapBase<TSlot> : IReadOnlyDictionary<Identifier, TSlot>
    where TSlot : IPrototypeConfigSlot
{
    private readonly Dictionary<Identifier, TSlot?> definedSlots = [];

    /// <inheritdoc/>
    public TSlot this[Identifier key] =>
        TryGetSlot(key, out var slot) ? slot : throw new KeyNotFoundException($"Slot not supported for key '{key}'.");

    /// <summary>
    ///     All possible keys for which slots could be created (but not necessarily have been yet). May return an empty
    ///     if no keys are known in advance, such as if all possible keys are valid, but otherwise should be a superset
    ///     of the keys of <see cref="CurrentSlots"/>.
    /// </summary>
    public abstract IEnumerable<Identifier> Keys { get; }

    /// <summary>
    ///     All currently-defined slots in this map.
    /// </summary>
    public IEnumerable<TSlot> CurrentSlots => definedSlots.Values.Where(slot => slot is not null)!;

    IEnumerable<TSlot> IReadOnlyDictionary<Identifier, TSlot>.Values => CurrentSlots;

    /// <summary>
    ///     Gets the slots in this map that have a config.
    /// </summary>
    public IEnumerable<TSlot> ConfiguredSlots => CurrentSlots.Where(slot => slot.HasConfig);

    /// <inheritdoc/>
    public int Count { get; private set; } = 0;

    /// <inheritdoc/>
    public bool ContainsKey(Identifier key)
    {
        return definedSlots.ContainsKey(key) && definedSlots[key] is not null;
    }

    /// <summary>
    ///     Applies the configs of all slots which have one to the given <paramref name="builder"/>, in
    ///     <see cref="OrderForApply"/> order. Returns <see langword="true"/> if any slot's config was applied.
    /// </summary>
    /// <param name="builder">The blueprint builder to apply the slots' configs to.</param>
    /// <param name="filter">Optional filter; only slots for which it returns <see langword="true"/> are applied.</param>
    /// <returns><see langword="true"/> if any slot's config was applied; otherwise, <see langword="false"/>.</returns>
    public bool ApplyAllConfigured(IBlueprintBuilder builder, Func<TSlot, bool>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        var didApplyAny = false;
        foreach (var slot in OrderForApply(ConfiguredSlots))
        {
            if (filter is null || filter(slot))
            {
                didApplyAny |= slot.Config.Apply(builder);
            }
        }

        return didApplyAny;
    }

    /// <summary>
    ///     Orders the given <paramref name="slots"/> for application to a blueprint builder.
    /// </summary>
    /// <remarks>
    ///     Defaults to slot creation order. Implementations with a meaningful order (such as catalog priority) should
    ///     override this so that application order does not depend on which slots happened to be accessed first.
    /// </remarks>
    /// <param name="slots">The slots to order.</param>
    /// <returns>The slots in the order they should be applied.</returns>
    protected virtual IEnumerable<TSlot> OrderForApply(IEnumerable<TSlot> slots) => slots;

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<Identifier, TSlot>> GetEnumerator()
    {
        return definedSlots.Where(slot => slot.Value is not null).GetEnumerator()!;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public bool TryGetSlot(Identifier key, [MaybeNullWhen(false)] out TSlot value)
    {
        // goal here is to avoid creating a slot more than once, but only do so lazily.

        if (definedSlots.TryGetValue(key, out var slot))
        {
            value = slot!;
        }
        else if (TryCreateSlot(key, out var newSlot))
        {
            definedSlots[key] = value = newSlot;
        }
        else
        {
            definedSlots[key] = value = default;
        }

        return value is not null;
    }

#pragma warning disable CS8769 // Nullability attributes are missing on dictionary interfaces in netstandard
    bool IReadOnlyDictionary<Identifier, TSlot>.TryGetValue(Identifier key, [MaybeNullWhen(false)] out TSlot value) =>
        TryGetSlot(key, out value);
#pragma warning restore CS8769

    /// <summary>
    ///     Attempts to create a new slot for the given <paramref name="name"/>. Returns <see langword="true"/> only if
    ///     the slot was successfully created.
    /// </summary>
    /// <param name="name">The identifier to create the slot for.</param>
    /// <param name="slot">The created slot, if possible.</param>
    /// <returns><see langword="true"/> if the slot was successfully created; otherwise, <see langword="false"/>.</returns>
    protected abstract bool TryCreateSlot(Identifier name, [MaybeNullWhen(false)] out TSlot slot);

    /// <summary>
    ///     Slot map implementation which creates a slot on first access by invoking a given factory function.
    /// </summary>
    /// <param name="parent">The parent config for each slot.</param>
    /// <param name="keys">The keys for which slots could be created.</param>
    /// <param name="factory">The factory function to create slots.</param>
    public class FromFactory(IPrototypeConfig parent, IEnumerable<Identifier> keys, FromFactory.Factory factory)
        : PrototypeConfigSlotMapBase<TSlot>
    {
        /// <summary>
        ///     The factory delegate for creating a slot of type <typeparamref name="TSlot"/> for a given parent config
        ///     and name.
        /// </summary>
        /// <param name="parent">The parent configuration.</param>
        /// <param name="name">The name of the slot to create.</param>
        /// <param name="slot">The created slot, if successful.</param>
        /// <returns>
        ///     <see langword="true"/> if the slot was successfully created; otherwise, <see langword="false"/>.
        /// </returns>
        public delegate bool Factory(IPrototypeConfig parent, Identifier name, [MaybeNullWhen(false)] out TSlot slot);

        /// <inheritdoc/>
        public override IEnumerable<Identifier> Keys { get; } = [.. keys];

        /// <inheritdoc/>
        protected override bool TryCreateSlot(Identifier name, [MaybeNullWhen(false)] out TSlot slot) =>
            factory(parent, name, out slot);
    }
}
