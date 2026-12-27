using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Builder used by configs to construct a blueprint.
/// </summary>
public interface IBlueprintBuilder
{
    /// <summary>
    ///     Base context for the blueprint.
    /// </summary>
    public ITypedDictionary<IBlueprintContext> Context { get; }

    /// <summary>
    ///     Configures a handler to invoke before creating an instance of the subject.
    /// </summary>
    /// <param name="preCreateHandler">The handler to invoke.</param>
    public void ConfigurePreCreate(BlueprintConfigAction preCreateHandler);

    /// <summary>
    ///     Configures a handler to invoke after creating an instance of the subject.
    /// </summary>
    /// <param name="postCreateHandler">The handler to invoke.</param>
    public void ConfigurePostCreate(BlueprintConfigAction postCreateHandler);

    /// <summary>
    ///     Builds the blueprint.
    /// </summary>
    /// <returns>The built blueprint.</returns>
    public IBlueprint Build();
}

/// <summary>
///     Builder used by configs to construct a blueprint for a(n) <typeparamref name="TSubject"/> subject.
/// </summary>
/// <typeparam name="TSubject">The type of the subject for which the blueprint is being built.</typeparam>
public interface IBlueprintBuilder<out TSubject> : IBlueprintBuilder
{
    /// <summary>
    ///     Configures a handler to invoke after creating an instance of the subject.
    /// </summary>
    /// <param name="postCreateHandler">The handler to invoke.</param>
    public void ConfigurePostCreate(BlueprintSubjectAction<TSubject> postCreateHandler);

    /// <inheritdoc cref="IBlueprintBuilder.Build"/>
    public new IBlueprint<TSubject> Build();

    IBlueprint IBlueprintBuilder.Build() => Build();
}
