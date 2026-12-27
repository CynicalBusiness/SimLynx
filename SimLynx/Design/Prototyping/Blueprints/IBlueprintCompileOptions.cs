namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Options for compiling a blueprint for a(n) <typeparamref name="TSubject"/> subject.
/// </summary>
/// <typeparam name="TSubject">The type of the subject.</typeparam>
public interface IBlueprintCompileOptions<TSubject> : IBlueprintInstanceOptions<TSubject>
{
    /// <summary>
    ///     The prototype used to compile the blueprint.
    /// </summary>
    public IPrototype Prototype { get; }

    /// <summary>
    ///     The factory used to create instances of the <typeparamref name="TSubject"/> subject.
    /// </summary>
    public BlueprintSubjectFactory<TSubject> SubjectFactory { get; }
}
