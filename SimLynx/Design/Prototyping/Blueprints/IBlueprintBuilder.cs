using Autofac;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Builder used by configs to construct a blueprint.
/// </summary>
public interface IBlueprintBuilder
{
    /// <summary>
    ///     The prototype whose blueprint is being built.
    /// </summary>
    /// <remarks>
    ///     Configs applied from elsewhere (such as a base prototype's configs, replayed into a derived prototype's
    ///     builder) can use this to tell which prototype is actually being compiled.
    /// </remarks>
    public IPrototype Prototype { get; }

    /// <summary>
    ///     Base context for the blueprint.
    /// </summary>
    public ITypedDictionary<IBlueprintContext?> Context { get; }

    /// <summary>
    ///     The container of the compilation this builder is part of.
    /// </summary>
    /// <remarks>
    ///     This container is only valid for the duration of the compilation: configs may use it while applying (e.g.
    ///     to create compile-time values), but must <em>not</em> capture it in handlers or other compiled state.
    ///     Handlers should use <see cref="IBlueprintInstanceConfig.Container"/> instead.
    /// </remarks>
    public IComponentContext Container { get; }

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
