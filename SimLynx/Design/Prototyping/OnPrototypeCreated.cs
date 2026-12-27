namespace SimLynx.Design.Prototyping;

/// <summary>
///     Hook event raised after a prototype is created within a registry.
/// </summary>
/// <param name="registry">The registry in which the prototype was created.</param>
/// <param name="prototype">The prototype that was created.</param>
public class OnPrototypeCreated(IPrototypeRegistry registry, IPrototype prototype)
{
    /// <summary>
    ///     The registry in which the prototype was created.
    /// </summary>
    public IPrototypeRegistry Registry { get; } = registry;

    /// <summary>
    ///     The prototype that was created.
    /// </summary>
    public IPrototype Prototype { get; } = prototype;
}
