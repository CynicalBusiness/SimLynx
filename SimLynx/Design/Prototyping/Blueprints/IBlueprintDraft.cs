using System.Collections.Generic;
using SimLynx.Core;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     A mutable draft of a blueprint for a(n) <typeparamref name="TSubject"/> subject.
/// </summary>
/// <typeparam name="TSubject"></typeparam>
public interface IBlueprintDraft<TSubject>
    : IBlueprintBuilder<TSubject>,
        IBlueprintCompileOptions<TSubject>,
        IMergeable<IBlueprintOptions>
{
    /// <inheritdoc cref="IBlueprintBuilder.Prototype"/>
    public new IPrototype Prototype { get; }

    /// <inheritdoc cref="IBlueprintInstanceOptions{TSubject}.PreCreateHandlers"/>
    public new List<BlueprintConfigAction> PreCreateHandlers { get; }

    IReadOnlyCollection<BlueprintConfigAction> IBlueprintInstanceOptions<TSubject>.PreCreateHandlers =>
        PreCreateHandlers;

    /// <inheritdoc cref="IBlueprintInstanceOptions{TSubject}.PostCreateHandlers"/>
    public new List<BlueprintSubjectAction<TSubject>> PostCreateHandlers { get; }

    IReadOnlyCollection<BlueprintSubjectAction<TSubject>> IBlueprintInstanceOptions<TSubject>.PostCreateHandlers =>
        PostCreateHandlers;

    IReadOnlyTypedDictionary<IBlueprintContext?> IBlueprintOptions.Context =>
        ((IBlueprintBuilder<TSubject>)this).Context;

    void IBlueprintBuilder.ConfigurePreCreate(BlueprintConfigAction preCreateHandler)
    {
        PreCreateHandlers.Add(preCreateHandler);
    }

    void IBlueprintBuilder.ConfigurePostCreate(BlueprintConfigAction postCreateHandler)
    {
        PostCreateHandlers.Add((config, _) => postCreateHandler.Invoke(config));
    }

    void IBlueprintBuilder<TSubject>.ConfigurePostCreate(BlueprintSubjectAction<TSubject> postCreateHandler)
    {
        PostCreateHandlers.Add(postCreateHandler);
    }
}
