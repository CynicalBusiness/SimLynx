using Autofac;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Represents options to create a new instance of a subject from a blueprint.
/// </summary>
public interface IBlueprintCreateOptions : IBlueprintOptions
{
    /// <summary>
    ///     The container used to resolve dependencies for the subject being created.
    /// </summary>
    public IComponentContext Container { get; }
}

/// <summary>
///     Represents options to create a new instance of a <typeparamref name="TSubject"/> subject from a blueprint.
/// </summary>
public interface IBlueprintCreateOptions<in TSubject> : IBlueprintCreateOptions, IBlueprintInstanceOptions<TSubject> { }
