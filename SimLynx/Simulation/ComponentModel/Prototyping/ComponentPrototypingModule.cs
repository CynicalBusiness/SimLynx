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

        // every top-level entity prototype compiles its component graph, even without any configuration; nested
        // (owned) entities are part of their parent's graph instead. Applies after the base config (so base entities
        // contribute first) and before the components config (so the graph draft exists for it to contribute to)
        builder.RegisterPrototypeConfigSlot(
            new(ComponentGraphConfig.SlotName, typeof(ComponentGraphConfig<>))
            {
                Eager = true,
                Priority = Priorities.Higher,
                Predicate = parent => parent.Prototype is { Parent: null },
            }
        );
    }
}
