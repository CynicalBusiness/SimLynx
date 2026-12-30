using Autofac;
using SimLynx.Design;

namespace SimLynx.Simulation.ComponentModel.Schema;

internal class ComponentSchemasModule : Module
{
    protected override void Load(ContainerBuilder builder)
    {
        // note: schema definitions are registered against their exact component type only; definitions for base types
        // are collected by walking the type hierarchy, so contravariant registration sources must not be used here
        builder
            .RegisterType<ComponentSchemaDefinitionResolver>()
            .As<IComponentSchemaDefinitionResolver>()
            .InstancePerDesign();

        // one schema per component type per design; the generic resolver delegates to the shared non-generic one
        builder.RegisterType<ComponentSchemaResolver>().As<IComponentSchemaResolver>().InstancePerDesign();
        builder
            .RegisterGeneric(typeof(ComponentSchemaResolver<>))
            .As(typeof(IComponentSchemaResolver<>))
            .InstancePerDesign();
    }
}
