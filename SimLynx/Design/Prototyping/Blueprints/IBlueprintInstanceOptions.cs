using System.Collections.Generic;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Represents options for creating an instance of a <typeparamref name="TSubject"/> subject.
/// </summary>
/// <typeparam name="TSubject">The type of subject for which these options apply.</typeparam>
public interface IBlueprintInstanceOptions<in TSubject>
    : IBlueprintOptions,
        ICloneable<IBlueprintInstanceOptions<TSubject>>
{
    /// <summary>
    ///     Handlers to invoke before creating an instance of the subject.
    /// </summary>
    public IReadOnlyCollection<BlueprintConfigAction> PreCreateHandlers { get; }

    /// <summary>
    ///     Handlers to invoke after creating an instance of the subject.
    /// </summary>
    public IReadOnlyCollection<BlueprintSubjectAction<TSubject>> PostCreateHandlers { get; }
}
