using System;
using System.ComponentModel;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     A single configuration for a prototype.
/// </summary>
public interface IPrototypeConfig : ICopyable<IPrototypeConfig>
{
    /// <summary>
    ///     The ID of this configuration, unique for the config's slot.
    /// </summary>
    public Identifier Name { get; }

    /// <summary>
    ///     The slot in which this configuration is defined, if any.
    /// </summary>
    public IPrototypeConfigSlot Slot { get; }

    /// <summary>
    ///     Indicates that this configuration should reset any previous configurations for the same feature, acting
    ///     as if this configuration is the first defined for the feature, completely overriding the others.
    /// </summary>
    /// <remarks>
    ///     When copying this config to another, if this value is set, the other config is reset.
    ///     <br/>
    ///     Settings this value does not actually clear the state of any configs, only indicates that this config
    ///     should "reset" the feature and be treated as first when applying.
    ///     <br/>
    ///     To clear the state of this config specifically, use <see cref="Clear"/> instead, or <see cref="Reset"/> to
    ///     clear and set this value.
    /// </remarks>
    public bool IsReset { get; set; }

    /// <summary>
    ///     Clears this config.
    /// </summary>
    /// <remarks>
    ///     This method wipes the state of *this* config, effectively returning it to its default state, but does not
    ///     affect other configs for the same feature (such as on base prototypes) that may have been applied.
    ///     <br/>
    ///     To explicitly reset the feature, use <see cref="Reset"/> instead.
    /// </remarks>
    public void Clear();

    /// <summary>
    ///     Resets this config, effectively running <see cref="Clear"/> and setting <see cref="IsReset"/> to
    ///     <see langword="true"/>.
    /// </summary>
    public void Reset();

    /// <summary>
    ///     Validates this configuration, throwing an exception if it is invalid in its current state.
    /// </summary>
    public void Validate();

    /// <summary>
    ///     Applies this configuration to a blueprint <paramref name="builder"/>.
    /// </summary>
    /// <param name="builder">The blueprint builder to which this configuration should be applied.</param>
    /// <returns>True if the configuration was applied, false if none was done/needed.</returns>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public bool Apply(IBlueprintBuilder builder);
}

/// <summary>
///     A type of <see cref="IPrototypeConfig"/> for a <typeparamref name="TSubject"/> subject.
/// </summary>
public interface IPrototypeConfig<in TSubject> : IPrototypeConfig
{
    /// <summary>
    ///     The concrete type of subject this config configures.
    /// </summary>
    public Type SubjectType { get; }

    /// <summary>
    ///     Applies this configuration to a blueprint <paramref name="builder"/>.
    /// </summary>
    /// <param name="builder">The blueprint builder to which this configuration should be applied.</param>
    /// <returns>True if the configuration was applied, false if none was done/needed.</returns>
    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public bool Apply(IBlueprintBuilder<TSubject> builder);

    bool IPrototypeConfig.Apply(IBlueprintBuilder builder)
    {
        if (builder is IBlueprintBuilder<TSubject> subjectBuilder)
        {
            return Apply(subjectBuilder);
        }
        return false;
    }
}
