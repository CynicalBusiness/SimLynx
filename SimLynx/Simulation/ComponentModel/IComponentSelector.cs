using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Selector which selects components in a tree based on some criteria.
/// </summary>
public interface IComponentSelector
{
    /// <summary>
    /// Selects all components in the same system that match the criteria of this selector, starting
    /// from the given <paramref name="origin"/> component.
    /// </summary>
    /// <param name="origin">The component address to start the selection from.</param>
    /// <returns>The component addresses that match the selection criteria.</returns>
    public IEnumerable<ComponentAddress> Select(ComponentAddress origin);

    /// <summary>
    /// Tries to get the container component an implicit dependency could be added to. If none are valid for this
    /// selector for the given <paramref name="origin"/>, returns false.
    /// </summary>
    /// <param name="origin">The component address to start the selection from.</param>
    /// <param name="container">The container component address if found; otherwise, null.</param>
    /// <returns>True if a valid container was found; otherwise, false.</returns>
    public bool TryGetImplicitContainer(ComponentAddress origin, [MaybeNullWhen(false)] out ComponentAddress container);
}
