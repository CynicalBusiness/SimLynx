using Autofac;
using SimLynx.Simulation.ComponentModel;

namespace SimLynx.Features.World;

/// <summary>
/// Registers the world feature's components (their schema definitions) with the container.
/// </summary>
public class WorldModule : Module
{
    /// <inheritdoc/>
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterComponent<Transform.Def>();
        builder.RegisterComponent<Mover.Def>();
    }
}
