using Autofac;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel;

internal class ComponentModelModule : Module
{
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterModule<ComponentPrototypingModule>();

        builder.RegisterComponent(new Entity.Config());
    }
}
