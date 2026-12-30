using SimLynx.Design.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

/// <summary>
/// Base class for a prototype of a <see cref="Component"/>.
/// </summary>
/// <remarks>
/// Like any <see cref="Prototype{TSubject}"/>, a component prototype is itself a config slot, so child components are
/// component prototypes held as slots of their parent's <see cref="ComponentsConfig{TSubject}"/>.
/// </remarks>
/// <param name="name">The name of the prototype.</param>
/// <param name="configCatalog">The catalog of config slots to use for this prototype.</param>
/// <param name="parent">
/// The parent config of this prototype, if it is nested (such as a child component in a
/// <see cref="ComponentsConfig{TSubject}"/>); top-level prototypes have no parent.
/// </param>
public class ComponentPrototype<TComponent>(
    Identifier name,
    PrototypeConfigSlotCatalog configCatalog,
    IPrototypeConfig? parent = null
) : Prototype<TComponent>(name, configCatalog, parent), IComponentPrototype<TComponent>
    where TComponent : Component
{
    /// <inheritdoc/>
    public override bool IsAbstract
    {
        get => base.IsAbstract || typeof(TComponent).IsAbstract;
        init => base.IsAbstract = value;
    }
}
