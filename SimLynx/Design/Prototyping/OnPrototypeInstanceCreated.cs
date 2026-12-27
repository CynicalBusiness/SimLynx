using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Hook event raised after a blueprint creates an instance of its subject type.
/// </summary>
/// <param name="blueprint">The blueprint that created the instance.</param>
/// <param name="instance">The instance that was created.</param>
public class OnPrototypeInstanceCreated(IBlueprint blueprint, object? instance)
{
    /// <summary>
    ///     The blueprint that created the instance.
    /// </summary>
    public IBlueprint Blueprint { get; } = blueprint;

    /// <summary>
    ///     The instance that was created.
    /// </summary>
    public object? Instance { get; } = instance;
}
