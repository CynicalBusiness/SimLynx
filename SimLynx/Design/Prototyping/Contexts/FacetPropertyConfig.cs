using System.Collections.Generic;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Design.Prototyping.Properties;
using SimLynx.Discovery.Content;

namespace SimLynx.Design.Prototyping.Contexts;

/// <inheritdoc cref="IFacetPropertyConfig{TSubject, TFacet}"/>
public class FacetPropertyConfig<TSubject, TFacet>(IPrototypePropertyConfig<TFacet> property)
    : IFacetPropertyConfig<TSubject, TFacet>
    where TSubject : class, IPrototypeSubject
    where TFacet : class, IPrototypeFacet
{
    /// <inheritdoc/>
    public IPrototypePropertyConfig<TFacet> Property { get; } = property;

    /// <inheritdoc/>
    public Identifier Name => Property.Name;

    /// <inheritdoc/>
    public bool IsEmpty => Property.IsEmpty;

    /// <inheritdoc/>
    public IEnumerable<IContentProvider> Attributions => Property.Attributions;

    IPrototypePropertyConfig IFacetPropertyConfig.Property => Property;

    /// <inheritdoc/>
    public bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        return false;
    }

    /// <inheritdoc/>
    public void Clear()
    {
        Property.Clear();
    }

    /// <inheritdoc/>
    public void Reset()
    {
        Property.IsReset();
    }
}
