using Autofac;
using SimLynx.Design;
using SimLynx.Simulation.ComponentModel.Schema;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Extension methods related to the component model.
/// </summary>
public static class ComponentModelExtensions
{
    extension(ContainerBuilder @this)
    {
        /// <summary>
        /// Registers a component's schema definition type with the container.
        /// </summary>
        /// <remarks>
        /// The definition is instantiated by the container (once per design), so it may have services injected. It is
        /// registered as the interfaces it implements, i.e. as the <see cref="IComponentSchemaDefinition{TComponent}"/>
        /// of the exact component type it is for (and as <see cref="IComponentSchemaDefinition"/>); definitions for
        /// base component types are collected by walking the component type hierarchy.
        /// </remarks>
        /// <typeparam name="TDefinition">The type of the component schema definition.</typeparam>
        public void RegisterComponent<TDefinition>()
            where TDefinition : class, IComponentSchemaDefinition
        {
            // the component type can't come from ComponentType here, as there is no instance at registration time, so
            // this relies on the implemented IComponentSchemaDefinition<> interface instead; investigate a different
            //? approach if that ever becomes a problem (e.g. definitions implementing it for more than one component type)
            @this.RegisterType<TDefinition>().AsImplementedInterfaces().InstancePerDesign();
        }
    }
}
