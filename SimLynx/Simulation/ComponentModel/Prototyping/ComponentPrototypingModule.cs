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
            new(ComponentConfigSlot.SlotId, typeof(ComponentConfigSlot<>))
            {
                ConfigTypes = [typeof(IComponentConfig<>), typeof(ComponentConfig<,>)],
                Priority = Priorities.Low,
            }
        );

        builder.RegisterPrototypeConfigSlot(
            new(ComponentDef.SlotId, typeof(ComponentDef.ConfigSlot<>))
            {
                Priority = Priorities.VeryHigh, // want to make sure the facet configures before component slot does
            }
        );
    }
}
