using System;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     An immutable compiled blueprint for a prototype, containing all information necessary to create, configure, or
///     otherwise build an object in which it is a prototype of.
/// </summary>
public interface IBlueprint
{
    /// <summary>
    ///     The prototype this blueprint was compiled from.
    /// </summary>
    public IPrototype Prototype { get; }

    /// <summary>
    ///     The context compiled into this blueprint, shared with every instance it creates.
    /// </summary>
    public IReadOnlyTypedDictionary<IBlueprintContext?> Context { get; }

    /// <summary>
    ///     Creates a new instance from this blueprint.
    /// </summary>
    /// <param name="options">Options to create the instance.</param>
    /// <returns>A new instance.</returns>
    public object? CreateInstance(IBlueprintCreateOptions options);
}

/// <summary>
///     An immutable compiled blueprint for a prototype, containing all information necessary to create, configure, or
///     otherwise build a(n) <typeparamref name="TSubject"/> instance.
/// </summary>
/// <typeparam name="TSubject">The type of object this blueprint creates.</typeparam>
public interface IBlueprint<out TSubject> : IBlueprint
{
    IPrototype IBlueprint.Prototype => Prototype;

    /// <summary>
    ///     Creates a new <typeparamref name="TSubject"/> instance from this blueprint.
    /// </summary>
    /// <param name="options">Options to create the <typeparamref name="TSubject"/> instance.</param>
    /// <returns>A new instance of <typeparamref name="TSubject"/>.</returns>
    public TSubject CreateInstance(IBlueprintCreateOptions<TSubject> options);

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">
    ///     If <paramref name="options"/> are not options to create a <typeparamref name="TSubject"/>.
    /// </exception>
    object? IBlueprint.CreateInstance(IBlueprintCreateOptions options)
    {
        ArgumentNullException.ThrowIfNull(options, nameof(options));

        // note: the typed overload must be called explicitly; with untyped options, this would call itself
        return options is IBlueprintCreateOptions<TSubject> typedOptions
            ? CreateInstance(typedOptions)
            : throw new ArgumentException(
                $"Options for {options.SubjectType} cannot create an instance of {typeof(TSubject)}.",
                nameof(options)
            );
    }
}
