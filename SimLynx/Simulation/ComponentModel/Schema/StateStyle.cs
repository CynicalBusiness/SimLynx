namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Base type for the markers which describe the style (storage flavor) of a declared state.
/// </summary>
/// <remarks>
/// Styles are abstract and never instantiated; they exist only as the <c>TStyle</c> type argument of
/// <see cref="IComponentStateBuilder{TValue, TStyle}"/>, so that extension methods can target every style
/// (<c>where TStyle : StateStyle</c>) or only one (e.g. <c>where TStyle : UnmanagedStateStyle</c>), similar to the
/// registration style of Autofac's <c>IRegistrationBuilder&lt;TLimit, TActivatorData, TRegistrationStyle&gt;</c>.
/// </remarks>
public abstract class StateStyle
{
    private protected StateStyle() { }
}

/// <summary>
/// Style of a state whose value type meets the <see langword="unmanaged"/> constraint: the expected, fast path.
/// </summary>
/// <seealso cref="ComponentSchemaExtensions"/>
public abstract class UnmanagedStateStyle : StateStyle
{
    private protected UnmanagedStateStyle() { }
}

/// <summary>
/// Style of a state whose value type may be managed (a reference type, or a struct containing references): the escape
/// hatch for values which cannot be unmanaged.
/// </summary>
/// <remarks>
/// The engine protects the column (the references) but not the objects referenced, so managed state should be
/// immutable or exclusively owned by its row.
/// </remarks>
public abstract class ManagedStateStyle : StateStyle
{
    private protected ManagedStateStyle() { }
}
