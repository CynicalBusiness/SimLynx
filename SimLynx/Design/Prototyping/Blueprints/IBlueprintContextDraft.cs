namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     A blueprint context entry which is still being assembled while a blueprint is built, and is replaced by its
///     final form when the blueprint is built.
/// </summary>
/// <remarks>
///     <para>
///     Lets several configs (including those replayed from base prototypes) contribute to one compiled value: the first
///     config to need the draft adds it to the builder's context, every config adds what it knows, and the draft
///     compiles the final value once every config has applied.
///     </para>
///     <para>
///     When the blueprint is built, every draft is built first (while all drafts remain in the context, in unspecified
///     order), then each is replaced by its result.
///     </para>
/// </remarks>
public interface IBlueprintContextDraft : IBlueprintContext
{
    /// <summary>
    ///     Builds the final context entry from this draft.
    /// </summary>
    /// <param name="builder">The builder of the blueprint being built.</param>
    /// <returns>
    ///     The final entry, stored under its own type in place of the draft, or <see langword="null"/> to only remove the
    ///     draft.
    /// </returns>
    public IBlueprintContext? Build(IBlueprintBuilder builder);
}
