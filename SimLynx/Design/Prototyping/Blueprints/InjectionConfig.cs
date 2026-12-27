using System.Collections.Immutable;
using Autofac.Core;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Configuration for Autofac injection of a blueprint subject.
/// </summary>
/// <param name="Parameters">Parameters to pass during injection.</param>
public record class InjectionConfig(ImmutableList<Parameter> Parameters) : IBlueprintContext
{
    /// <summary>
    ///     Default injection configuration.
    /// </summary>
    public static readonly InjectionConfig Default = new([]);
}
