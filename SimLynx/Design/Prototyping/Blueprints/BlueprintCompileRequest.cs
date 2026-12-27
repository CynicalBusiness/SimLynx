using System;
using System.Collections.Generic;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Represents a request to compile a prototype into a blueprint.
/// </summary>
public class BlueprintCompileRequest<TSubject>(IPrototype<TSubject> prototype) : IBlueprintCompileOptions<TSubject>
{
    /// <inheritdoc cref="IBlueprintCompileOptions{TSubject}.Prototype"/>
    public IPrototype<TSubject> Prototype { get; } = prototype;

    IPrototype IBlueprintCompileOptions<TSubject>.Prototype => Prototype;

    /// <summary>
    ///     Options to provide to the blueprint compilation process.
    /// </summary>
    public IReadOnlyTypedDictionary<IBlueprintContext>? Options { get; init; }

    public BlueprintSubjectFactory<TSubject> SubjectFactory => throw new NotImplementedException();

    public IReadOnlyCollection<BlueprintConfigAction> PreCreateHandlers => throw new NotImplementedException();

    public IReadOnlyCollection<BlueprintSubjectAction<TSubject>> PostCreateHandlers =>
        throw new NotImplementedException();

    public IReadOnlyTypedDictionary<IBlueprintContext> Context => throw new NotImplementedException();

    public Type SubjectType => throw new NotImplementedException();

    public IBlueprintInstanceOptions<TSubject> Clone()
    {
        throw new NotImplementedException();
    }
}
