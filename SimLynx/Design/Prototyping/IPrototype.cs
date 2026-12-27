using System;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Base interface for all prototypes.
/// </summary>
/// <remarks>
///     In essence, a prototype is a object that contains information necessary to create, configure, or otherwise build
///     an object in which it is a prototype of.
/// </remarks>
public interface IPrototype : IPrototypeConfigSlot<IPrototypeConfigMap>
{
    /// <summary>
    ///     The base prototype of this prototype, if any.
    /// </summary>
    /// <remarks>
    ///     This base prototype is used to implement prototype inheritance, where a prototype can inherit properties and
    ///     configuration from another prototype <em>and</em> allows for oop-like checks for objects against
    ///     prototypes.
    /// </remarks>
    public IPrototype? Base { get; }

    /// <summary>
    ///     Indicates this prototype is abstract, meaning it cannot be compiled into a blueprint directly, but can be
    ///     used as a base prototype for other prototypes.
    /// </summary>
    public bool IsAbstract { get; }

    /// <summary>
    ///     The type of object this prototype prototypes.
    /// </summary>
    public Type SubjectType { get; }

    /// <summary>
    ///     Compiles this prototype into a stable, immutable blueprint for creating instances of its subject.
    /// </summary>
    /// <param name="request">The compilation request, providing the compilation's container and initial context.</param>
    /// <returns>A compiled blueprint for this prototype.</returns>
    public IBlueprint Compile(BlueprintCompileRequest request);
}

/// <inheritdoc cref="IPrototype"/>
/// <typeparam name="TSubject">The type of object this prototype prototypes.</typeparam>
public interface IPrototype<out TSubject> : IPrototype
{
    /// <inheritdoc cref="IPrototype.Compile(BlueprintCompileRequest)"/>
    public new IBlueprint<TSubject> Compile(BlueprintCompileRequest request);

    IBlueprint IPrototype.Compile(BlueprintCompileRequest request) => Compile(request);
}
