using System;
using System.Collections.Generic;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     The root config of a subject prototype: a map of catalog configs, plus an optional value factory and value
///     configurations for the subject itself.
/// </summary>
/// <remarks>
///     This non-generic surface allows working with root configs whose subject type is only known to be compatible
///     (e.g. a base prototype of a supertype).
/// </remarks>
public interface ISubjectPrototypeConfig : IPrototypeConfigMap, IValuePrototypeConfig
{
    /// <summary>
    ///     Applies only this prototype's own configs to the <paramref name="builder"/>, skipping the base prototype
    ///     (<see cref="BasePrototypeConfig.SlotName"/>) slot so that no inherited configuration is applied.
    /// </summary>
    /// <param name="builder">The blueprint builder to apply to.</param>
    /// <returns><see langword="true"/> if any config was applied; otherwise, <see langword="false"/>.</returns>
    public bool ApplyLocal(IBlueprintBuilder builder);

    /// <summary>
    ///     Creates a new subject value using the explicitly configured
    ///     <see cref="IValuePrototypeConfig{TValue}.ValueFactory"/>, if any.
    /// </summary>
    /// <param name="context">The context passed to the value factory.</param>
    /// <param name="value">The created value, if a value factory is configured.</param>
    /// <returns><see langword="true"/> if a value factory is configured; otherwise, <see langword="false"/>.</returns>
    public bool TryCreateValue(object? context, out object? value);

    /// <summary>
    ///     Applies this config's value configurations (see <see cref="IValuePrototypeConfig{TValue}.Configure"/>) to
    ///     the given <paramref name="value"/>, which must be an instance of the config's subject type.
    /// </summary>
    /// <param name="value">The value to configure.</param>
    /// <param name="context">The context passed to the configurations.</param>
    /// <returns>The configured value, which may be a different instance than <paramref name="value"/>.</returns>
    public object? ConfigureValue(object? value, object? context);
}

/// <summary>
///     A type of prototype config that allows for general configuration of a subject using any config available in a
///     provided <see cref="PrototypeConfigSlotCatalog"/>, such as from the DI container.
/// </summary>
/// <remarks>
///     This is the root config of a <see cref="Prototype{TSubject}"/>. Its slots are applied in catalog order (see
///     <see cref="PrototypeConfigSlotCatalog"/>). The value half of this config (<see cref="IValuePrototypeConfig{TValue}.ValueFactory"/>
///     and configurations) is not used by ordinary subject prototypes, but is used by context prototypes to create
///     and transform the context value (see <see cref="Contexts.ContextsPrototypeConfig"/>).
/// </remarks>
/// <typeparam name="TSubject">The type of the subject being configured.</typeparam>
public class SubjectPrototypeConfig<TSubject>
    : ValuePrototypeConfigBase<TSubject>,
        IPrototypeConfigMap<IPrototypeConfigSlot, TSubject>,
        ISubjectPrototypeConfig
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
    public PrototypeConfigSlotCatalog.SlotMap<TSubject, IPrototypeConfig> Slots { get; }

    /// <inheritdoc/>
    public Type SubjectType => typeof(TSubject);

    /// <inheritdoc/>
    public IPrototypeConfigSlot? this[Identifier name] => Slots.TryGetSlot(name, out var slot) ? slot : null;

    /// <inheritdoc/>
    public IEnumerable<IPrototypeConfigSlot> CurrentSlots => Slots.CurrentSlots;

    /// <inheritdoc/>
    public IEnumerable<Identifier> Keys => Slots.Keys;

    /// <inheritdoc/>
    public bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        return Slots.ApplyAllConfigured(builder);
    }

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        return Slots.ApplyAllConfigured(builder);
    }

    /// <inheritdoc/>
    public bool ApplyLocal(IBlueprintBuilder builder)
    {
        return Slots.ApplyAllConfigured(builder, slot => slot.Name != BasePrototypeConfig.SlotName);
    }

    /// <inheritdoc/>
    public bool TryCreateValue(object? context, out object? value)
    {
        if (ValueFactory is { } factory)
        {
            value = factory(context);
            return true;
        }

        value = null;
        return false;
    }

    /// <inheritdoc/>
    public object? ConfigureValue(object? value, object? context)
    {
        if (value is not TSubject subject)
        {
            throw new ArgumentException(
                $"Value '{value}' is not an instance of the subject type '{typeof(TSubject)}'.",
                nameof(value)
            );
        }

        if (!HasConfigurations && PostConfigurations.Count == 0)
        {
            return subject;
        }

        return CombineConfigurations()(subject, context);
    }
}
