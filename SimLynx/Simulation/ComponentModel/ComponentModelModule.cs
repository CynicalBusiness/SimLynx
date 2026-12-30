using Autofac;
using SimLynx.Simulation.ComponentModel.Prototyping;
using SimLynx.Simulation.ComponentModel.Schema;

namespace SimLynx.Simulation.ComponentModel;

internal class ComponentModelModule : Module
{
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterModule<ComponentPrototypingModule>();
        builder.RegisterModule<ComponentSchemasModule>();

        builder.RegisterComponent<Entity.Def>();
    }
}
