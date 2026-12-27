namespace SimLynx.Design.Prototyping;

/// <summary>
///     A slot that may hold a config.
/// </summary>
public interface IPrototypeConfigSlot : ICopyable<IPrototypeConfigSlot>
{
    /// <summary>
    ///     The name of the slot and config it may hold.
    /// </summary>
    public Identifier Name { get; }

    /// <summary>
    ///     The parent config this slot is defined in.
    /// </summary>
    public IPrototypeConfig? Parent { get; }

    /// <summary>
    ///     The config defined in this slot, creating it if not already.
    /// </summary>
    public IPrototypeConfig Config { get; }

    /// <summary>
    ///     Indicates whether this slot has a config created.
    /// </summary>
    public bool HasConfig { get; }
}

/// <summary>
///     A slot that may hold a <typeparamref name="TConfig"/> config.
/// </summary>
/// <typeparam name="TConfig">The type of configuration this slot holds.</typeparam>
public interface IPrototypeConfigSlot<out TConfig> : IPrototypeConfigSlot
    where TConfig : class, IPrototypeConfig
{
    /// <inheritdoc cref="IPrototypeConfigSlot.Config"/>
    public new TConfig Config { get; }

    IPrototypeConfig IPrototypeConfigSlot.Config => Config;
}
