using System;
using SimLynx.Core.Collections;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Represents options for a blueprint.
/// </summary>
public interface IBlueprintOptions
{
    /// <summary>
    ///     Per-instance context options.
    /// </summary>
    public IReadOnlyTypedDictionary<IBlueprintContext?> Context { get; }

    /// <summary>
    ///     The concrete type of subject being built.
    /// </summary>
    public Type SubjectType { get; }
}
