using System;
using Autofac;
using Autofac.Core;
using SimLynx.Core;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     A standard base slot implementation which lazily creates a config on first access by invoking a given factory
///     function.
/// </summary>
/// <typeparam name="TConfig">The type of the configuration.</typeparam>
public abstract class PrototypeConfigSlotBase<TConfig> : IPrototypeConfigSlot<TConfig>
    where TConfig : class, IPrototypeConfig
{
    /// <summary>
    ///     Creates a factory function to create slots when invoked with a name and parent config.
    /// </summary>
    /// <param name="factory">The factory function to create the configuration.</param>
    /// <returns>
    ///     A function that creates a <see cref="PrototypeConfigSlotBase{TConfig}"/> when invoked with a name and
    ///     parent config.
    /// </returns>
    public static Func<Identifier, IPrototypeConfig, PrototypeConfigSlotBase<TConfig>> CreateFactory(
        FromFactory.Factory factory
    ) => (name, parent) => new FromFactory(name, parent, factory);

    private readonly Lazy<TConfig> configLazy;

    /// <param name="name">The name of the configuration slot.</param>
    /// <param name="parent">The parent configuration.</param>
    public PrototypeConfigSlotBase(Identifier name, IPrototypeConfig? parent)
    {
        Name = name;
        Parent = parent;
        configLazy = new(CreateConfig);
    }

    /// <inheritdoc/>
    public TConfig Config => configLazy.Value;

    /// <inheritdoc/>
    public Identifier Name { get; }

    /// <inheritdoc/>
    public IPrototypeConfig? Parent { get; }

    /// <inheritdoc/>
    public bool HasConfig => configLazy.IsValueCreated;

    /// <summary>
    ///     Invoked to create a config for this slot.
    /// </summary>
    /// <remarks>
    ///     This method is only invoked once, and the result is cached for future accesses to <see cref="Config"/>.
    /// </remarks>
    /// <returns>The created configuration.</returns>
    protected abstract TConfig CreateConfig();

    /// <inheritdoc/>
    public void CopyTo(IPrototypeConfigSlot target)
    {
        if (HasConfig)
        {
            Config.CopyTo(target.Config);
        }
    }

    /// <summary>
    ///     Slot implementation which creates a config on first access by invoking a given factory function.
    /// </summary>
    /// <param name="name">The name of the configuration slot.</param>
    /// <param name="parent">The parent configuration.</param>
    /// <param name="factory">The factory function to create the configuration.</param>
    public class FromFactory(Identifier name, IPrototypeConfig parent, FromFactory.Factory factory)
        : PrototypeConfigSlotBase<TConfig>(name, parent)
    {
        /// <summary>
        ///     The factory delegate for creating a configuration of type <typeparamref name="TConfig"/> for a
        ///     given slot.
        /// </summary>
        /// <param name="slot">The prototype config slot for which to create the configuration.</param>
        /// <returns>The created configuration of type <typeparamref name="TConfig"/>.</returns>
        public delegate TConfig Factory(IPrototypeConfigSlot slot);

        /// <inheritdoc/>
        protected override TConfig CreateConfig() => factory(this);
    }

    /// <summary>
    ///     <see cref="PrototypeConfigSlotBase{TConfig}"/> implementation which creates a config on first access by
    ///     resolving it from a given Autofac container.
    /// </summary>
    /// <remarks>
    ///     The slot itself is passed as a parameter when resolving using a <see cref="CovariantTypedParameter"/>.
    /// </remarks>
    /// <param name="name">The name of the configuration slot.</param>
    /// <param name="parent">The parent configuration.</param>
    /// <param name="container">The Autofac container to resolve the configuration from.</param>
    public class FromContainer(Identifier name, IPrototypeConfig parent, IComponentContext container)
        : PrototypeConfigSlotBase<TConfig>(name, parent)
    {
        /// <summary>
        ///     Additional parameters to pass to the container when resolving the configuration.
        /// </summary>
        public Parameter[] Parameters { get; init; } = [];

        /// <inheritdoc/>
        protected override TConfig CreateConfig() =>
            container.Resolve<TConfig>([
                new CovariantTypedParameter(GetType(), this, typeof(IPrototypeConfig)),
                .. Parameters,
            ]);
    }
}
