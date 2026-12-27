using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Autofac;
using Autofac.Core;
using SimLynx.Core;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Prototype config catalog which can be used to resolve slots from the DI container.
/// </summary>
public class PrototypeConfigSlotCatalog
{
    /// <summary>
    ///     Throws an <see cref="ArgumentException"/> if the provided <paramref name="configType"/> is not a valid
    ///     config type or type definition. Valid config types must implement <see cref="IPrototypeConfig"/> and,
    ///     optionally, may be a generic type definition accepting a single generic argument, the concrete subject type.
    /// </summary>
    /// <param name="configType"></param>
    /// <exception cref="ArgumentException"></exception>
    public static void ThrowIfInvalidConfigType(Type configType)
    {
        if (!configType.IsAssignableTo(typeof(IPrototypeConfig)))
        {
            throw new ArgumentException(
                $"The provided slot type {configType} must implement IPrototypeConfig.",
                nameof(configType)
            );
        }

        if (configType.IsGenericTypeDefinition && configType.GetGenericArguments().Length != 1)
        {
            throw new ArgumentException(
                $"The provided slot type {configType} is a generic type definition, but it must accept exactly one generic argument.",
                nameof(configType)
            );
        }
    }

    /// <summary>
    ///     Creates a new catalog of prototype configuration slots.
    /// </summary>
    /// <remarks>
    ///     Definitions are stable-sorted by descending priority for slot configuration; equal-priority definitions
    ///     retain registration order.
    /// </remarks>
    /// <param name="slotDefs">The slot definitions to include in the catalog.</param>
    /// <param name="container">The Autofac container used to resolve slot instances.</param>
    public PrototypeConfigSlotCatalog(IEnumerable<Definition> slotDefs, IComponentContext container)
    {
        Entries =
        [
            .. slotDefs
                .Select((def, i) => (def, i))
                .OrderBy(tuple => tuple.def.Priority, PriorityComparer.Default)
                .Select((tuple, i) => new Entry(tuple.def, container, sortIndex: i, registrationIndex: tuple.i)),
        ];

        EntriesByName = Entries.ToDictionary(entry => entry.Def.Name, entry => entry);
    }

    /// <summary>
    ///     List of all entries in this catalog, stable-sorted by descending priority and then registration order.
    /// </summary>
    public IReadOnlyList<Entry> Entries { get; }

    /// <summary>
    ///     Dictionary of all entries in this catalog, keyed by their slot name.
    /// </summary>
    public IReadOnlyDictionary<Identifier, Entry> EntriesByName { get; }

    /// <summary>
    ///     Creates slots for all <typeparamref name="TConfig"/> configs in this catalog for the given
    /// <paramref name="parent"/>.
    /// </summary>
    /// <typeparam name="TSubject">The subject type being configured.</typeparam>
    /// <typeparam name="TConfig">The type of the configuration.</typeparam>
    /// <param name="parent">The parent config instance.</param>
    /// <returns>A dictionary of created slots keyed by their identifiers.</returns>
    public SlotMap<TSubject, TConfig> CreateSlots<TSubject, TConfig>(IPrototypeConfig parent)
        where TSubject : class, IPrototypeSubject
        where TConfig : class, IPrototypeConfig
    {
        return new(parent, this);
    }

    /// <summary>
    ///     Creates slots for all configs in this catalog for the given <paramref name="parent"/>.
    /// </summary>
    /// <typeparam name="TSubject">The subject type being configured.</typeparam>
    /// <param name="parent">The parent config instance.</param>
    /// <returns>A dictionary of created slots keyed by their identifiers.</returns>
    public SlotMap<TSubject, IPrototypeConfig> CreateSlots<TSubject>(IPrototypeConfig parent)
        where TSubject : class, IPrototypeSubject
    {
        return CreateSlots<TSubject, IPrototypeConfig>(parent);
    }

    /// <summary>
    ///     Prototype config slot implementation which resolves configs based on defs registered to the catalog.
    /// </summary>
    /// <typeparam name="TConfig">The type of configuration this slot holds.</typeparam>
    public class Slot<TConfig> : PrototypeConfigSlotBase<TConfig>.FromFactory
        where TConfig : class, IPrototypeConfig
    {
        /// <inheritdoc cref="Slot{TConfig}"/>
        /// <remarks>
        ///     If the <paramref name="def"/> has <see cref="Definition.Eager"/> set, the config will be resolved
        ///     immediately; otherwise, it will be resolved lazily on first access.
        /// </remarks>
        /// <param name="def">The slot definition.</param>
        /// <param name="configFactory">The factory function to create the config instance.</param>
        /// <param name="parent">The parent config this slot is defined in.</param>
        public Slot(Definition def, IPrototypeConfig parent, Factory configFactory)
            : base(def.Name, parent, configFactory)
        {
            if (def.Eager)
            {
                // force eager creation of the config by accessing it immediately
                _ = Config;
            }
        }
    }

    /// <summary>
    ///     Helper to store and lazily resolve catalog slots.
    /// </summary>
    /// <remarks>
    ///     Configured slots are applied in catalog order: descending priority, then registration order.
    /// </remarks>
    /// <typeparam name="TSubject">The subject type of the configuration.</typeparam>
    /// <typeparam name="TConfig">The type of configuration this slot holds.</typeparam>
    public class SlotMap<TSubject, TConfig> : PrototypeConfigSlotMapBase<Slot<TConfig>>
        where TConfig : class, IPrototypeConfig
    {
        private readonly IPrototypeConfig parent;
        private readonly PrototypeConfigSlotCatalog catalog;

        /// <summary>
        ///     Creates a new lazy slots map for the given <paramref name="parent"/> config and <paramref name="catalog"/>.
        /// </summary>
        /// <param name="parent">The parent config instance.</param>
        /// <param name="catalog">The catalog containing slot definitions.</param>
        public SlotMap(IPrototypeConfig parent, PrototypeConfigSlotCatalog catalog)
        {
            this.parent = parent;
            this.catalog = catalog;

            foreach (var eagerEntry in catalog.Entries.Where(entry => entry.Def.Eager))
            {
                // eagerly initialize slots whose def is eager
                TryGetSlot(eagerEntry.Def.Name, out _);
            }
        }

        /// <inheritdoc/>
        public override IEnumerable<Identifier> Keys => catalog.EntriesByName.Keys;

        /// <inheritdoc/>
        protected override IEnumerable<Slot<TConfig>> OrderForApply(IEnumerable<Slot<TConfig>> slots) =>
            slots.OrderBy(slot => catalog.EntriesByName[slot.Name].SortIndex);

        /// <inheritdoc/>
        protected override bool TryCreateSlot(Identifier name, [MaybeNullWhen(false)] out Slot<TConfig> slot)
        {
            if (
                catalog.EntriesByName.TryGetValue(name, out var entry)
                && entry.TryCreateSlot<TSubject, TConfig>(parent, out slot)
            )
            {
                return true;
            }

            slot = null;
            return false;
        }
    }

    /// <summary>
    ///     Definition of a slot for use in a slot catalog.
    /// </summary>
    public class Definition
    {
        /// <summary>
        ///     Creates a new catalog entry for a prototype configuration slot.
        /// </summary>
        /// <param name="slotName">Name of the slot.</param>
        /// <param name="configType">Concrete type of the slot.</param>
        /// <exception cref="ArgumentException">If the slot name or type is invalid</exception>
        public Definition(Identifier slotName, Type configType)
        {
            if (!slotName.IsSpecified)
            {
                throw new ArgumentException("Slot name cannot be empty or unspecified.", nameof(slotName));
            }

            ThrowIfInvalidConfigType(configType);

            Name = slotName;
            ConfigType = configType;
        }

        /// <summary>
        ///     Name of the configured slot.
        /// </summary>
        public Identifier Name { get; }

        /// <summary>
        ///     Type of the config to be used in this slot. Must implement <see cref="IPrototypeConfig"/> and may be
        ///     an open generic type that will be closed with the subject type of the prototype when resolved.
        /// </summary>
        public Type ConfigType { get; }

        /// <summary>
        ///     Indicates this slot should be eagerly initialized when the prototype is created, rather than lazily when
        ///     a config is first requested from it.
        /// </summary>
        public bool Eager { get; init; } = false;

        /// <summary>
        ///     Priority of the slot. Higher-priority slots will be configured first. Equal-priority slots retain
        ///     registration order.
        /// </summary>
        public sbyte Priority { get; init; } = Priorities.Default;

        /// <summary>
        ///     Optional function to determine whether this slot is valid for a given parent config. If not provided,
        ///     the slot is always valid.
        /// </summary>
        public Func<IPrototypeConfig, bool> Predicate { get; init; } = static _ => true;
    }

    /// <summary>
    ///     Entry in a slot catalog.
    /// </summary>
    /// <param name="def">The slot definition.</param>
    /// <param name="container">The Autofac container used to resolve slot instances.</param>
    /// <param name="sortIndex">The sort index of this entry in the catalog.</param>
    /// <param name="registrationIndex">The index of the order slots were registered.</param>
    public class Entry(Definition def, IComponentContext container, int sortIndex, int registrationIndex)
    {
        /// <summary>
        ///     The slot definition for this entry.
        /// </summary>
        public Definition Def { get; } = def;

        /// <summary>
        ///     The sorting index of this entry in the catalog, determining the order in which slots are configured.
        /// </summary>
        public int SortIndex { get; } = sortIndex;

        /// <summary>
        ///     The index of the order slots were registered.
        /// </summary>
        public int RegistrationIndex { get; } = registrationIndex;

        /// <summary>
        ///     Tries to create a slot for the given <paramref name="parent"/> based on this entry's definition.
        /// </summary>
        /// <typeparam name="TSubject">The subject type being configured.</typeparam>
        /// <param name="parent">The parent config instance for which to create the config slot.</param>
        /// <param name="slot">The created slot if successful; otherwise, null.</param>
        /// <returns>True if the slot was successfully created; otherwise, false.</returns>
        public bool TryCreateSlot<TSubject>(
            IPrototypeConfig parent,
            [MaybeNullWhen(false)] out Slot<IPrototypeConfig> slot
        )
            where TSubject : class, IPrototypeSubject
        {
            return TryCreateSlot<TSubject, IPrototypeConfig>(parent, out slot);
        }

        /// <summary>
        ///     Tries to create a <typeparamref name="TConfig"/> slot for the given <paramref name="parent"/> based on
        ///     this entry's definition.
        /// </summary>
        /// <remarks>
        ///     A slot is only created if the definition's predicate accepts the parent, its config type can be closed
        ///     for <typeparamref name="TSubject"/> (if generic), the resulting config type is a
        ///     <typeparamref name="TConfig"/>, and the config type is registered with the container under this
        ///     entry's slot name. Otherwise, the slot is treated as unavailable.
        /// </remarks>
        /// <typeparam name="TSubject">The subject type being configured.</typeparam>
        /// <typeparam name="TConfig">The type of configuration the slot holds.</typeparam>
        /// <param name="parent">The parent config instance for which to create the config slot.</param>
        /// <param name="slot">The created slot if successful; otherwise, null.</param>
        /// <returns>True if the slot was successfully created; otherwise, false.</returns>
        public bool TryCreateSlot<TSubject, TConfig>(
            IPrototypeConfig parent,
            [MaybeNullWhen(false)] out Slot<TConfig> slot
        )
            where TConfig : class, IPrototypeConfig
        {
            if (!Def.Predicate.Invoke(parent))
            {
                goto fail;
            }

            var serviceType = Def.ConfigType;
            if (serviceType.IsGenericTypeDefinition)
            {
                try
                {
                    serviceType = serviceType.MakeGenericType(typeof(TSubject));
                }
                catch (ArgumentException)
                {
                    // generic constraints are not satisfied for this subject type
                    goto fail;
                }
            }

            if (!serviceType.IsAssignableTo(typeof(TConfig)))
            {
                goto fail;
            }

            var service = new KeyedService(Def.Name, serviceType);
            if (!container.IsRegisteredService(service))
            {
                goto fail;
            }

            slot = new Slot<TConfig>(
                Def,
                parent,
                (s) =>
                    (TConfig)
                        container.ResolveService(
                            service,
                            [
                                CovariantTypedParameter.From(s, typeof(IPrototypeConfigSlot)),
                                CovariantTypedParameter.From(parent, typeof(IPrototypeConfig)),
                            ]
                        )
            );
            return true;

            fail:
            slot = null;
            return false;
        }
    }
}
