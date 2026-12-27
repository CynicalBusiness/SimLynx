using System;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Standard base implementation of a prototype.
/// </summary>
/// <remarks>
///     Contains default implementations and helpers suitable for most prototypes.
/// </remarks>
/// <param name="name">The name of the prototype.</param>
/// <param name="parent">
///     The parent config of this prototype, if it is nested in another config (such as a context prototype); top-level
///     prototypes have no parent.
/// </param>
/// <param name="configCatalog">The catalog of config slots to use for this prototype.</param>
public class Prototype<TSubject>(
    Identifier name,
    PrototypeConfigSlotCatalog configCatalog,
    IPrototypeConfig? parent = null
)
    : PrototypeConfigSlotBase<SubjectPrototypeConfig<TSubject>>(name, parent),
        IPrototype<TSubject>
    where TSubject : class, IPrototypeSubject
{
    private readonly PrototypeConfigSlotCatalog configCatalog =
        configCatalog ?? throw new ArgumentNullException(nameof(configCatalog));

    /// <summary>
    ///     The config responsible for applying the base prototype to the subject, if any.
    /// </summary>
    public BasePrototypeConfig<TSubject>? BaseConfig => Config.GetConfig(BasePrototypeConfig<TSubject>.SlotKey);

    /// <inheritdoc cref="IPrototype.Base"/>
    public IPrototype? Base
    {
        get => BaseConfig?.Base;
        set => BaseConfig?.Base = value;
    }

    /// <inheritdoc/>
    public virtual bool IsAbstract { get; init; } = false;

    /// <inheritdoc/>
    public Type SubjectType => typeof(TSubject);

    IPrototypeConfig IPrototypeConfigSlot.Config => Config;
    IPrototypeConfigMap IPrototypeConfigSlot<IPrototypeConfigMap>.Config => Config;

    /// <inheritdoc/>
    public IBlueprint<TSubject> Compile(BlueprintCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var builder = Blueprint<TSubject>.Draft.FromContainer<TSubject>(this, request.Container);
        builder.Context.Merge(request.Context);
        Config.Apply(builder);
        return builder.Build();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{GetType().Name}<{typeof(TSubject).Name}>{Name}";
    }

    /// <inheritdoc/>
    protected override SubjectPrototypeConfig<TSubject> CreateConfig()
    {
        return new SubjectPrototypeConfig<TSubject>(this, configCatalog);
    }
}
