using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Graphs;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

/// <summary>
/// Static helpers for <see cref="ComponentsConfig{TSubject}"/>.
/// </summary>
public static class ComponentsConfig
{
    /// <summary>
    /// The slot name of the components config.
    /// </summary>
    public static readonly Identifier SlotName = "components";

    private static readonly ConcurrentDictionary<Type, Symbol> typeSymbols = new();
    private static readonly ConcurrentDictionary<Symbol, Type> typesBySymbol = new();

    /// <summary>
    /// Determines whether the given <paramref name="type"/> can be used as a child component type.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns><c>true</c> if the type is a closed <see cref="Component"/> class type; otherwise, <c>false</c>.</returns>
    public static bool IsValidComponentType(Type type) =>
        type.IsClass && !type.ContainsGenericParameters && typeof(Component).IsAssignableFrom(type);

    /// <summary>
    /// Gets the name of the slot for a child component of the given <paramref name="componentType"/> and optional
    /// <paramref name="givenName"/>.
    /// </summary>
    /// <remarks>
    /// The canonical name of the component type is the <see cref="Identifier.Specifier"/>, and the given name (if any)
    /// is the <see cref="Identifier.Qualifier"/>. An empty given name is the same as no given name.
    /// </remarks>
    /// <param name="componentType">The component type.</param>
    /// <param name="givenName">The given name of the component, if any.</param>
    /// <returns>The slot name for the child component.</returns>
    /// <exception cref="ArgumentException">If <paramref name="componentType"/> is not a valid component type.</exception>
    public static Identifier GetComponentName(Type componentType, string? givenName = null)
    {
        ArgumentNullException.ThrowIfNull(componentType, nameof(componentType));
        if (!IsValidComponentType(componentType))
        {
            throw new ArgumentException(
                $"The type {componentType} is not a valid component type.",
                nameof(componentType)
            );
        }

        var typeSymbol = typeSymbols.GetOrAdd(
            componentType,
            static type =>
            {
                var symbol = Symbol.For(type.ToString());
                typesBySymbol.TryAdd(symbol, type);
                return symbol;
            }
        );

        return new(string.IsNullOrEmpty(givenName) ? Symbol.Empty : Symbol.For(givenName), typeSymbol);
    }

    /// <inheritdoc cref="GetComponentName(Type, string?)"/>
    /// <typeparam name="TComponent">The component type.</typeparam>
    public static Identifier GetComponentName<TComponent>(string? givenName = null)
        where TComponent : Component => GetComponentName(typeof(TComponent), givenName);

    /// <summary>
    /// Attempts to parse a child component slot name into its component type and, if present, given name.
    /// </summary>
    /// <param name="name">The slot name to parse.</param>
    /// <param name="componentType">The parsed component type, if successful.</param>
    /// <param name="givenName">The parsed given name, if present.</param>
    /// <returns><c>true</c> if the name was successfully parsed; otherwise, <c>false</c>.</returns>
    /// <seealso cref="GetComponentName(Type, string?)"/>
    public static bool TryParseComponentName(
        Identifier name,
        [NotNullWhen(true)] out Type? componentType,
        out string? givenName
    )
    {
        givenName = null;

        // the type must be named, and a given name (if any) must be too
        if (!name.Specifier.IsNamed || (name.IsQualified && !name.Qualifier.IsNamed))
        {
            componentType = null;
            return false;
        }

        if (
            !typesBySymbol.TryGetValue(name.Specifier, out componentType)
            && !AppDomain.CurrentDomain.TryFindType(name.Specifier.Description, IsValidComponentType, out componentType)
        )
        {
            componentType = null;
            return false;
        }

        if (!IsValidComponentType(componentType))
        {
            componentType = null;
            return false;
        }

        givenName = name.IsQualified ? name.Qualifier.Description : null;
        return true;
    }
}

/// <summary>
/// Prototype config which holds the child components of a component prototype.
/// </summary>
public interface IComponentsConfig : IPrototypeConfigMap<IComponentPrototype>
{
    /// <summary>
    /// The child component prototypes attached by this config (not including inherited ones), ordered by slot name.
    /// </summary>
    /// <remarks>
    /// A child is attached once its config exists, e.g. after <see cref="Get{TComponent}(string?)"/> or any
    /// configuration of it; merely looking up a slot does not attach it.
    /// </remarks>
    public IEnumerable<IComponentPrototype> AttachedComponents { get; }

    /// <summary>
    /// Gets the prototype of the child <typeparamref name="TComponent"/> component with the optional
    /// <paramref name="givenName"/>, attaching it if necessary.
    /// </summary>
    /// <typeparam name="TComponent">The type of the child component.</typeparam>
    /// <param name="givenName">The given name of the child component, if any.</param>
    /// <returns>The child component prototype.</returns>
    public ComponentPrototype<TComponent> Get<TComponent>(string? givenName = null)
        where TComponent : Component;
}

/// <summary>
/// Prototype config which holds the child components of a <typeparamref name="TSubject"/> component prototype.
/// </summary>
/// <remarks>
/// Each slot of this config is itself a nested <see cref="ComponentPrototype{TComponent}"/>, whose parent is this
/// config.
/// </remarks>
/// <typeparam name="TSubject">The type of the (parent) component being configured.</typeparam>
public class ComponentsConfig<TSubject> : PrototypeConfigBase<TSubject>, IComponentsConfig
    where TSubject : Component
{
    private readonly SlotMap slots;

    /// <summary>
    /// Creates a new components config for the given <paramref name="slot"/>.
    /// </summary>
    /// <param name="slot">The slot this config is associated with.</param>
    /// <param name="catalog">The catalog of config slots to use for child component prototypes.</param>
    public ComponentsConfig(IPrototypeConfigSlot slot, PrototypeConfigSlotCatalog catalog)
        : base(slot)
    {
        slots = new(this, catalog);
    }

    /// <inheritdoc/>
    public IComponentPrototype? this[Identifier name] => slots.TryGetSlot(name, out var slot) ? slot : null;

    /// <inheritdoc/>
    /// <remarks>Child components are open-ended, so no keys are known in advance.</remarks>
    public IEnumerable<Identifier> Keys => [];

    /// <inheritdoc/>
    public IEnumerable<IComponentPrototype> CurrentSlots => slots.CurrentSlots;

    /// <inheritdoc/>
    public IEnumerable<IComponentPrototype> AttachedComponents =>
        slots
            .ConfiguredSlots.OrderBy(slot => (string)slot.Name.Specifier, StringComparer.Ordinal)
            .ThenBy(slot => (string)slot.Name.Qualifier, StringComparer.Ordinal);

    /// <inheritdoc/>
    public ComponentPrototype<TComponent> Get<TComponent>(string? givenName = null)
        where TComponent : Component
    {
        var prototype = (ComponentPrototype<TComponent>)this[ComponentsConfig.GetComponentName<TComponent>(givenName)]!;
        _ = prototype.Config; // attaches the child
        return prototype;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Child components are not applied to their parent's blueprint like other configs. Instead, when applied within
    /// an entity's build (directly, or in a child component's build nested within it), this contributes the attached
    /// children to the node being built in the entity's component graph draft, reached through
    /// <see cref="PrototypeContext.Root"/>. Otherwise (e.g. when compiling a component prototype on its own), it does
    /// nothing.
    /// </remarks>
    public override bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        if (ComponentGraphDraft.Find(builder)?.GetNode(builder) is not { } node)
        {
            return false;
        }

        var attached = AttachedComponents.ToList();
        node.AddChildren(attached);
        return attached.Count > 0;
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
    public override void CopyTo(IPrototypeConfig other)
    {
        base.CopyTo(other);
        if (other is not IPrototypeConfigMap otherMap)
        {
            return;
        }

        foreach (var slot in slots.ConfiguredSlots)
        {
            if (otherMap[slot.Name] is { } otherSlot)
            {
                slot.Config.CopyTo(otherSlot.Config);
            }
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

    private sealed class SlotMap(ComponentsConfig<TSubject> parent, PrototypeConfigSlotCatalog catalog)
        : PrototypeConfigSlotMapBase<IComponentPrototype>
    {
        public override IEnumerable<Identifier> Keys => [];

        protected override bool TryCreateSlot(Identifier name, [MaybeNullWhen(false)] out IComponentPrototype slot)
        {
            if (!ComponentsConfig.TryParseComponentName(name, out var componentType, out var givenName))
            {
                slot = null;
                return false;
            }

            // always use the canonical name, so equivalent names share one prototype
            if (ComponentsConfig.GetComponentName(componentType, givenName) != name)
            {
                slot = null;
                return false;
            }

            slot = (IComponentPrototype)
                Activator.CreateInstance(
                    typeof(ComponentPrototype<>).MakeGenericType(componentType),
                    name,
                    catalog,
                    parent
                )!;
            return true;
        }
    }
}
