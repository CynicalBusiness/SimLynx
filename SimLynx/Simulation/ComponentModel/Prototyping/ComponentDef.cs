using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Contexts;
using SimLynx.Design.Prototyping.Properties;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

/// <summary>
/// Defines prototyping facets for a <see cref="Component"/>.
/// </summary>
/// <param name="prototype"></param>
public class ComponentDef(IPrototype prototype) : IPrototypeFacet
{
    /// <summary>
    /// The slot ID for the component facets config slot.
    /// </summary>
    public static Identifier SlotId { get; } = "componentFacets";

    /// <inheritdoc/>
    [Configurable(false)]
    public IPrototype Prototype { get; } = prototype;

    /// <summary>
    /// The name of the configured component.
    /// </summary>
    public Identifier Name { get; set; } = Identifier.Empty;

    /// <summary>
    /// Facet config slot for component facets on a <typeparamref name="TSubject"/> component prototype.
    /// </summary>
    /// <typeparam name="TSubject">The type of the component prototype.</typeparam>
    /// <param name="prototype">The component prototype.</param>
    /// <param name="context">The prototype context.</param>
    public class ConfigSlot<TSubject>(IPrototype<TSubject> prototype, IPrototypeContext context)
        : FacetConfigSlot<TSubject, ComponentDef>(prototype, context)
        where TSubject : Component { }
}
