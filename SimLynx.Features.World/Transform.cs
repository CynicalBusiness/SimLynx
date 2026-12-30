using System.Numerics;
using SimLynx.Simulation.ComponentModel;
using SimLynx.Simulation.ComponentModel.Schema;

namespace SimLynx.Features.World;

/// <summary>
/// Component which represents a physical 3D transformation (position, rotation, scale) of an entity in the world.
/// </summary>
public class Transform(IComponentContextInfo ctx) : Component(ctx)
{
    /// <summary>
    /// State for the local transformation matrix.
    /// </summary>
    protected readonly InstanceState<Matrix4x4> transform;

    internal sealed class Def : ComponentSchemaDefinition<Transform>
    {
        public override void Configure(IComponentSchemaBuilder<Transform> builder)
        {
            builder.State(x => x.transform);
        }
    }
}
