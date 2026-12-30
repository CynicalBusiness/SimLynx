using System;
using System.Collections.Generic;
using Autofac;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Represents a request to create a new instance of a subject from a blueprint.
/// </summary>
public class BlueprintCreateRequest<TSubject>(IComponentContext container) : IBlueprintCreateOptions<TSubject>
{
    /// <inheritdoc/>
    public IComponentContext Container { get; init; } = container;

    /// <inheritdoc/>
    public IReadOnlyTypedDictionary<IBlueprintContext?> Context { get; init; } =
        TypedDictionary<IBlueprintContext?>.Readonly.Empty;

    /// <inheritdoc/>
    public Type SubjectType => typeof(TSubject);

    /// <inheritdoc/>
    public IReadOnlyCollection<BlueprintConfigAction> PreCreateHandlers { get; init; } = [];

    /// <inheritdoc/>
    public IReadOnlyCollection<BlueprintSubjectAction<TSubject>> PostCreateHandlers { get; init; } = [];

    /// <inheritdoc/>
    public IBlueprintInstanceOptions<TSubject> Clone()
    {
        return new BlueprintCreateRequest<TSubject>(Container)
        {
            Context = Context,
            PreCreateHandlers = PreCreateHandlers,
            PostCreateHandlers = PostCreateHandlers,
        };
    }
}
