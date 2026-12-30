using SimLynx.Design.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

/// <summary>
/// A prototype for an <see cref="Entity"/>.
/// </summary>
/// <typeparam name="TEntity">The type of entity.</typeparam>
/// <param name="name">The name of the prototype.</param>
/// <param name="configCatalog">The catalog of config slots to use for this prototype.</param>
/// <param name="parent">The parent config of this prototype, if it is nested; top-level prototypes have no parent.</param>
public class EntityPrototype<TEntity>(
    Identifier name,
    PrototypeConfigSlotCatalog configCatalog,
    IPrototypeConfig? parent = null
) : ComponentPrototype<TEntity>(name, configCatalog, parent)
    where TEntity : Entity { }
