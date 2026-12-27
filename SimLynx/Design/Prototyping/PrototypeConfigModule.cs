using Autofac;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Module which registers a prototype configuration slot type.
/// </summary>
public class PrototypeConfigModule(PrototypeConfigSlotCatalog.Definition options) : Module
{
    /// <inheritdoc/>
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterInstance(options).AsSelf();

        // only register the config type itself, keyed by slot name; lookup and closing of generic config types for a
        // subject is the catalog's responsibility
        if (options.ConfigType.IsGenericTypeDefinition)
        {
            builder
                .RegisterGeneric(options.ConfigType)
                .Keyed(options.Name, options.ConfigType)
                .InstancePerDependency();
        }
        else
        {
            builder.RegisterType(options.ConfigType).Keyed(options.Name, options.ConfigType).InstancePerDependency();
        }
    }
}
