using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Hook event raised before a blueprint creates an instance of its subject type.
/// </summary>
/// <param name="Blueprint">The blueprint that is creating the instance.</param>
/// <param name="Config">The configuration context of the blueprint creation process.</param>
public record OnPrototypeInstanceCreating(IBlueprint Blueprint, IBlueprintInstanceConfig Config);
