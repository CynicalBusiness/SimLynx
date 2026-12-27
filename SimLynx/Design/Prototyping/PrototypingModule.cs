using Autofac;
using SimLynx.Core;
using SimLynx.Core.Hooks;
using SimLynx.Design.Prototyping.Contexts;
using SimLynx.Design.Prototyping.Parameters;
using SimLynx.Design.Prototyping.Properties;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Module for registering the prototyping system with an Autofac container.
/// </summary>
public sealed class PrototypingModule : Module
{
    /// <inheritdoc/>
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterType<PrototypeConfigSlotCatalog>().AsSelf().InstancePerDesign();

        // builtin config types
        builder.RegisterPrototypeConfigSlot(
            new(PrototypePropertiesConfig.SlotName, typeof(PrototypePropertiesConfig<>))
            {
                Priority = Priorities.High,
                Eager = true,
            }
        );
        builder.RegisterPrototypeConfigSlot(
            new(BasePrototypeConfig.SlotName, typeof(BasePrototypeConfig<>)) { Priority = Priorities.VeryHigh }
        );

        builder.RegisterPrototypeConfigSlot(
            new(ParametersPrototypeConfig.SlotName, typeof(ParametersPrototypeConfig)) { Priority = Priorities.Low }
        );
        builder.RegisterPrototypeConfigSlot(
            new(ContextsPrototypeConfig.SlotName, typeof(ContextsPrototypeConfig))
            {
                Priority = ContextsPrototypeConfig.SlotPriority,
            }
        );

        // hooks
        builder.RegisterHook<OnPrototypeCreated>();
        builder.RegisterHook<OnPrototypeInstanceCreating>();
        builder.RegisterHook<OnPrototypeInstanceCreated>();
    }
}
