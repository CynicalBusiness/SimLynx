using System;
using System.Diagnostics.CodeAnalysis;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     General prototype property which configures a value.
/// </summary>
public interface IValuePrototypeConfig : IPrototypeConfig
{
    /// <summary>
    ///     The type of the value for this configuration.
    /// </summary>
    public Type ValueType { get; }

    /// <summary>
    ///     Whether this configuration has a value to apply to the target property.
    /// </summary>
    /// <remarks>
    ///     A configuration for a required property which has no value may be an error if the type is unable to be constructed.
    /// </remarks>
    public bool HasValue { get; }

    /// <summary>
    ///     Whether this configuration has any configurations to apply to the value.
    /// </summary>
    public bool HasConfigurations { get; }
}

/// <summary>
///     A prototype config which configures a <typeparamref name="TValue"/> value.
/// </summary>
/// <typeparam name="TValue">The type of value this configures.</typeparam>
public interface IValuePrototypeConfig<TValue> : IValuePrototypeConfig
{
    /// <summary>
    ///     A function that configures a <typeparamref name="TValue"/> value for a value prototype config.
    /// </summary>
    /// <param name="current">The current value of the <typeparamref name="TValue"/>.</param>
    /// <param name="context">The context in which the value is being configured.</param>
    /// <returns>The configured value of the <typeparamref name="TValue"/>.</returns>
    public delegate TValue Configuration(TValue current, object? context = null);

    /// <summary>
    ///     A function that provides a <typeparamref name="TValue"/> value for a value prototype config.
    /// </summary>
    /// <param name="context">The context in which the value is being provided.</param>
    /// <returns>The provided value of the <typeparamref name="TValue"/>.</returns>
    public delegate TValue Provider(object? context = null);

    /// <summary>
    ///     The current factory function to create a value from this configuration, if any.
    /// </summary>
    public Provider? ValueFactory { get; set; }

    /// <summary>
    ///     Tries to create a factory function to create a value from this configuration, based on the current
    /// <see cref="ValueFactory"/> or a default provider if one is available.
    /// </summary>
    /// <param name="factory">The created factory function if successful.</param>
    /// <returns><c>true</c> if a factory function was successfully created; otherwise, <c>false</c>.</returns>
    public bool TryCreateFactory([MaybeNullWhen(false)] out Provider factory);

    /// <summary>
    ///     Combines all configurations in this config into a single configuration that applies all of them in order.
    /// </summary>
    /// <returns>A combined configuration that applies all configurations in this config in order.</returns>
    public Configuration CombineConfigurations();

    /// <summary>
    ///     Adds a configuration to the value this config configures.
    /// </summary>
    /// <param name="configuration">The configuration to apply to the value.</param>
    public void Configure(Configuration configuration);

    /// <summary>
    ///     Adds a configuration to the value this config configures which is applied after all other configurations.
    /// </summary>
    /// <param name="configuration">The configuration to apply to the value.</param>
    public void PostConfigure(Configuration configuration);
}
