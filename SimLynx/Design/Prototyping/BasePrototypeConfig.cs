using System;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Helpers for working with <see cref="BasePrototypeConfig{TSubject}"/>
/// </summary>
public static class BasePrototypeConfig
{
    /// <summary>
    /// The slot name for the base prototype config.
    /// </summary>
    public static readonly Identifier SlotName = "prototype";
}

/// <summary>
///     A config that applies a base prototype to a subject.
/// </summary>
/// <remarks>
///     This config essentially allows for prototypes to have sort-of inheritance, and is what provides
///     <see cref="IPrototype.Base"/> for most implementations.
/// </remarks>
public class BasePrototypeConfig<TSubject>(IPrototypeConfigSlot slot) : PrototypeConfigBase<TSubject>(slot)
{
    /// <summary>
    ///     Typed slot key for a <see cref="BasePrototypeConfig{TSubject}"/>.
    /// </summary>
    public static readonly TypeId<BasePrototypeConfig<TSubject>> SlotKey = new(BasePrototypeConfig.SlotName);

    /// <summary>
    ///     The base prototype to apply to the subject, if any.
    /// </summary>
    /// <remarks>
    ///     Updating a base type is only allowed when // TODO
    /// </remarks>
    public IPrototype? Base
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            if (value is not null)
            {
                if (!typeof(TSubject).IsAssignableTo(value.SubjectType))
                {
                    throw new ArgumentException(
                        $"Base prototype {value} must configure a subject assignable from {typeof(TSubject)}.",
                        nameof(value)
                    );
                }

                if (field is not null)
                {
                    // TODO settle on some rebasing rules
                }
            }

            field = value;
        }
    }

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        if (Base is not null && Base.Config is IPrototypeConfig<TSubject> baseConfig)
        {
            baseConfig.Apply(builder);
            PrototypeContext.Apply(builder, ctx => ctx with { Base = Base });
            return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public override void Clear()
    {
        base.Clear();
        Base = null;
    }

    /// <inheritdoc/>
    public override void CopyTo(IPrototypeConfig other)
    {
        base.CopyTo(other);
        if (other is BasePrototypeConfig<TSubject> otherBase)
        {
            otherBase.Base = Base;
        }
    }

    /// <inheritdoc/>
    public override void Validate()
    {
        base.Validate();
        Base?.Config.Validate();
    }
}
