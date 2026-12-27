namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// A system responsible for managing an entity and its components.
/// </summary>
public interface IEntitySystem { }

/// <summary>
/// A system responsible for managing a(n) <typeparamref name="TEntity"/> entity and its components.
/// </summary>
/// <typeparam name="TEntity">The type of the entity this system manages.</typeparam>
public interface IEntitySystem<TEntity> : IEntitySystem
    where TEntity : Entity { }
