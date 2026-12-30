using Autofac;
using SimLynx.Core;
using SimLynx.Design.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

internal class ComponentPrototypingModule : Module
{
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterModule(new PrototypeModule<Component>() { PrototypeImpl = typeof(ComponentPrototype<>) });
        builder.RegisterModule(new PrototypeModule<Entity>() { PrototypeImpl = typeof(EntityPrototype<>) });

        builder.RegisterPrototypeConfigSlot(
            new(ComponentsConfig.SlotName, typeof(ComponentsConfig<>)) { Priority = Priorities.Low }
        );
    }
}
