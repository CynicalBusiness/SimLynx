namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Builder for configuring a declared <see cref="IComponentStateSchema"/>.
/// </summary>
/// <remarks>
/// Configuration which applies to every style of state is declared here (or as extension methods constrained to
/// <c>where TStyle : StateStyle</c>); configuration specific to one style is provided by extension methods constrained
/// to that style, e.g. <c>where TStyle : UnmanagedStateStyle</c>.
/// </remarks>
/// <typeparam name="TValue">The type of the state value.</typeparam>
/// <typeparam name="TStyle">
/// The style of the state: <see cref="UnmanagedStateStyle"/> or <see cref="ManagedStateStyle"/>.
/// </typeparam>
public interface IComponentStateBuilder<out TValue, out TStyle>
    where TValue : notnull
    where TStyle : StateStyle
{
    /// <summary>
    /// Sets the tag (stable name) of the state, which defaults to the name of its field.
    /// </summary>
    /// <remarks>
    /// Tags must be unique among the states declared by the same component type.
    /// </remarks>
    /// <param name="tag">The tag of the state.</param>
    /// <returns>The builder instance.</returns>
    public IComponentStateBuilder<TValue, TStyle> WithTag(Identifier tag);
}
