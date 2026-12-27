using Autofac;
using SimLynx.Design;

namespace SimLynx.Simulation.ComponentModel;

/// <summary>
/// Extension methods related to the component model.
/// </summary>
public static class ComponentModelExtensions
{
    extension(ContainerBuilder @this)
    {
        /// <summary>
        /// Registers a type of component and its configuration type with the container.
        /// </summary>
        /// <typeparam name="TComponent">The type of the component.</typeparam>
        /// <typeparam name="TConfig">The type of the component's configuration.</typeparam>
        public void RegisterComponent<TComponent, TConfig>()
            where TComponent : Component
            where TConfig : IComponentTypeConfig<TComponent>
        {
            @this.RegisterType<TConfig>().As<IComponentTypeConfig<TComponent>>().InstancePerDesign();
        }

        /// <summary>
        /// Registers a type of component and its configuration instance with the container.
        /// </summary>
        /// <typeparam name="TComponent">The type of the component.</typeparam>
        /// <param name="config">The configuration instance for the component type.</param>
        public void RegisterComponent<TComponent>(IComponentTypeConfig<TComponent> config)
            where TComponent : Component
        {
            @this.RegisterInstance(config).As<IComponentTypeConfig<TComponent>>().InstancePerDesign();
        }
    }
}
