using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using SimLynx.Core;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Contexts;

/// <summary>
///     A prototype config holding the <see cref="IContextPrototype"/>s of a prototype, keyed by context type. Each
///     context prototype configures the value of its type in the blueprint context, during compilation.
/// </summary>
/// <remarks>
///     <para>
///         Context values are created and configured at <em>compile time</em>, and stored in the compilation's
///         context, so that all other configs (at every layer of inheritance) can read them while applying. The
///         compiled blueprint then carries them into every instance's context; they are shared by all instances and
///         should be treated as read-only after compilation.
///     </para>
///     <para>
///         Values are refined rather than replaced: if a value for a context type already exists (provided by the
///         compile request's caller, or by an earlier prototype), a context prototype only applies its own
///         configuration to it, unless it is reset (see <see cref="IPrototypeConfig.IsReset"/>). Mutable values may be
///         modified in place, so callers that provide one and don't want it modified should provide a clone.
///     </para>
///     <para>
///         Order of application, for a prototype <c>P</c> with inheritance chain <c>R → … → B → P</c>:
///         <list type="number">
///             <item>This config has a higher priority than the base prototype config, so contexts resolve first.</item>
///             <item>Context types resolve in <see cref="ContextPriorityAttribute"/> order, each one fully.</item>
///             <item>
///                 For each type, the context prototypes of <c>R</c>, …, <c>B</c>, <c>P</c> apply in that order, each
///                 applying its own base chain (oldest first) before itself.
///             </item>
///             <item>
///                 Any prototype already applied (e.g. a shared preset base) is skipped, so each applies once, at its
///                 first position. This also makes the contexts configs of the base prototypes no-ops when the base
///                 prototypes' configs are applied later.
///             </item>
///         </list>
///     </para>
/// </remarks>
public class ContextsPrototypeConfig : PrototypeConfigBase, IPrototypeConfigMap<IContextPrototype>
{
    /// <summary>
    ///     The slot name for context prototypes.
    /// </summary>
    public static readonly Identifier SlotName = "contexts";

    /// <summary>
    ///     The priority of the contexts slot: above the base prototype slot, so that contexts resolve across the
    ///     whole inheritance chain before any other config applies.
    /// </summary>
    public const sbyte SlotPriority = Priorities.VeryHigh | Priorities.Higher;

    private static readonly ConcurrentDictionary<Type, Identifier> namesByType = new();
    private static readonly ConcurrentDictionary<Identifier, Type> typesByName = new();

    /// <summary>
    ///     Gets the name (slot key) of context prototypes for the given context type.
    /// </summary>
    /// <remarks>
    ///     The name is the type's <see cref="Type.ToString"/> representation, which can be resolved back into the type
    ///     with <see cref="TryGetContextType"/>.
    /// </remarks>
    /// <param name="contextType">The context type.</param>
    /// <returns>The name of context prototypes for the type.</returns>
    public static Identifier GetContextName(Type contextType)
    {
        ArgumentNullException.ThrowIfNull(contextType, nameof(contextType));

        return namesByType.GetOrAdd(
            contextType,
            static type =>
            {
                var name = new Identifier(Symbol.For(type.ToString()));
                typesByName.TryAdd(name, type);
                return name;
            }
        );
    }

    /// <inheritdoc cref="GetContextName(Type)"/>
    /// <typeparam name="TContext">The context type.</typeparam>
    public static Identifier GetContextName<TContext>() => GetContextName(typeof(TContext));

    /// <summary>
    ///     Tries to get a valid context type from a context prototype <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The name of the context prototype.</param>
    /// <param name="contextType">The context type, if found and valid.</param>
    /// <returns><see langword="true"/> if a valid context type was found; otherwise, <see langword="false"/>.</returns>
    public static bool TryGetContextType(Identifier name, [NotNullWhen(true)] out Type? contextType)
    {
        if (
            !typesByName.TryGetValue(name, out contextType)
            && (
                name.IsQualified
                || !name.Specifier.IsNamed
                || !AppDomain.CurrentDomain.TryFindType(name.Specifier.Description, out contextType)
            )
        )
        {
            contextType = null;
            return false;
        }

        if (!IsValidContextType(contextType))
        {
            contextType = null;
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Indicates whether the given type can be prototyped as a context: a non-abstract class implementing both
    ///     <see cref="IBlueprintContext"/> and <see cref="IPrototypeSubject"/>.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns><see langword="true"/> if the type can be prototyped as a context.</returns>
    public static bool IsValidContextType(Type type) =>
        type.IsClass
        && !type.IsAbstract
        && !type.ContainsGenericParameters
        && typeof(IBlueprintContext).IsAssignableFrom(type)
        && typeof(IPrototypeSubject).IsAssignableFrom(type);

    private readonly SlotMap slots;

    /// <inheritdoc cref="ContextsPrototypeConfig"/>
    /// <param name="slot">The slot which holds this config.</param>
    /// <param name="catalog">The catalog of config slots used by the context prototypes.</param>
    public ContextsPrototypeConfig(IPrototypeConfigSlot slot, PrototypeConfigSlotCatalog catalog)
        : base(slot)
    {
        slots = new(this, catalog);
    }

    /// <inheritdoc/>
    public IContextPrototype? this[Identifier name] => slots.TryGetSlot(name, out var slot) ? slot : null;

    /// <summary>
    ///     Always empty: any valid context type may be configured.
    /// </summary>
    public IEnumerable<Identifier> Keys => [];

    /// <inheritdoc/>
    public IEnumerable<IContextPrototype> CurrentSlots => slots.CurrentSlots;

    /// <summary>
    ///     Gets the context prototype for the <typeparamref name="TContext"/> context type.
    /// </summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <returns>The context prototype.</returns>
    public ContextPrototype<TContext> Get<TContext>()
        where TContext : class, IPrototypeSubject, IBlueprintContext
    {
        return (ContextPrototype<TContext>)this[GetContextName<TContext>()]!;
    }

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        // resolve the context prototypes across the owner's inheritance chain, oldest first
        var layers = GetOwnerChain()
            .Select(prototype =>
                prototype.Config[SlotName] is { HasConfig: true, Config: ContextsPrototypeConfig contexts }
                    ? contexts
                    : null
            )
            .Where(contexts => contexts is not null)
            .Select(contexts => contexts!.slots.ConfiguredSlots);

        var byType = new Dictionary<Type, List<IContextPrototype>>();
        var typeOrder = new List<Type>();
        foreach (var contextPrototype in layers.SelectMany(layer => layer))
        {
            if (!byType.TryGetValue(contextPrototype.ContextType, out var list))
            {
                byType[contextPrototype.ContextType] = list = [];
                typeOrder.Add(contextPrototype.ContextType);
            }
            list.Add(contextPrototype);
        }

        var didApplyAny = false;
        foreach (var type in typeOrder.OrderBy(ContextPriorityAttribute.GetPriority, PriorityComparer.Default))
        {
            foreach (var contextPrototype in byType[type])
            {
                didApplyAny |= contextPrototype.ApplyTo(builder);
            }
        }

        return didApplyAny;
    }

    private IEnumerable<IPrototype> GetOwnerChain()
    {
        var chain = new List<IPrototype>();
        var visited = new HashSet<IPrototype>();
        for (var current = this.Prototype; current is not null; current = current.Base)
        {
            if (!visited.Add(current))
            {
                throw new PrototypeCompilationException(current, $"Inheritance cycle detected at {current}.");
            }
            chain.Add(current);
        }

        chain.Reverse();
        return chain;
    }

    /// <inheritdoc/>
    public override void Clear()
    {
        base.Clear();
        foreach (var slot in slots.ConfiguredSlots)
        {
            slot.Config.Clear();
        }
    }

    /// <inheritdoc/>
    public override void Validate()
    {
        base.Validate();
        foreach (var slot in slots.ConfiguredSlots)
        {
            slot.Config.Validate();
        }
    }

    private sealed class SlotMap(ContextsPrototypeConfig parent, PrototypeConfigSlotCatalog catalog)
        : PrototypeConfigSlotMapBase<IContextPrototype>
    {
        public override IEnumerable<Identifier> Keys => [];

        protected override bool TryCreateSlot(Identifier name, [MaybeNullWhen(false)] out IContextPrototype slot)
        {
            if (!TryGetContextType(name, out var contextType))
            {
                slot = null;
                return false;
            }

            // always use the canonical name for the type, so equivalent names share one prototype
            if (GetContextName(contextType) != name)
            {
                slot = null;
                return false;
            }

            slot = (IContextPrototype)
                Activator.CreateInstance(
                    typeof(ContextPrototype<>).MakeGenericType(contextType),
                    name,
                    catalog,
                    parent
                )!;
            return true;
        }
    }
}
