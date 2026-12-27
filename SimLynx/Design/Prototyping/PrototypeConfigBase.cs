using System;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Standard base class for prototype configs.
/// </summary>
public abstract class PrototypeConfigBase : IPrototypeConfig
{
    /// <summary>
    ///     Creates a new <see cref="PrototypeConfigBase"/> for the given <paramref name="slot"/>.
    /// </summary>
    /// <param name="slot">The slot this config is associated with.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="slot"/> is <c>null</c>.</exception>
    public PrototypeConfigBase(IPrototypeConfigSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot, nameof(slot));
        Slot = slot;
    }

    /// <inheritdoc/>
    public IPrototypeConfigSlot Slot { get; }

    /// <inheritdoc/>
    public Identifier Name => Slot.Name;

    /// <inheritdoc/>
    public virtual bool IsReset { get; set; } = false;

    /// <inheritdoc/>
    public virtual void Clear()
    {
        IsReset = false;
    }

    /// <inheritdoc/>
    public virtual void Reset()
    {
        Clear();
        IsReset = true;
    }

    /// <inheritdoc/>
    public virtual void CopyTo(IPrototypeConfig other)
    {
        if (IsReset)
        {
            other.Reset();
        }
    }

    /// <inheritdoc/>
    public virtual void Validate()
    {
        // no-op by default
    }

    /// <inheritdoc/>
    public abstract bool Apply(IBlueprintBuilder builder);
}

/// <summary>
///     Standard base class for prototype configs which configure a <typeparamref name="TSubject"/> subject type.
/// </summary>
/// <typeparam name="TSubject">The type of the prototype subject.</typeparam>
public abstract class PrototypeConfigBase<TSubject>(IPrototypeConfigSlot slot)
    : PrototypeConfigBase(slot),
        IPrototypeConfig<TSubject>
{
    /// <inheritdoc/>
    public Type SubjectType { get; } = typeof(TSubject);

    /// <inheritdoc/>
    public abstract bool Apply(IBlueprintBuilder<TSubject> builder);

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        if (builder is not IBlueprintBuilder<TSubject> typedBuilder)
        {
            return false;
        }

        return Apply(typedBuilder);
    }
}
