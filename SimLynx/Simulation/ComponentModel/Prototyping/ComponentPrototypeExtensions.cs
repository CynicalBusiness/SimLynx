using System;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Graphs;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

/// <summary>
/// Extension methods for component prototypes and their blueprints.
/// </summary>
public static class ComponentPrototypeExtensions
{
    extension(IComponentPrototype @this)
    {
        /// <summary>
        /// The config holding the child components of this prototype.
        /// </summary>
        /// <exception cref="InvalidOperationException">If the prototype does not support child components.</exception>
        public IComponentsConfig Components =>
            @this.Config[ComponentsConfig.SlotName]?.Config as IComponentsConfig
            ?? throw new InvalidOperationException($"Child components are not supported on prototype: {@this}");

        /// <summary>
        /// Gets the prototype of the child <typeparamref name="TComponent"/> component with the optional
        /// <paramref name="givenName"/>, attaching it if necessary.
        /// </summary>
        /// <typeparam name="TComponent">The type of the child component.</typeparam>
        /// <param name="givenName">The given name of the child component, if any.</param>
        /// <returns>The child component prototype.</returns>
        public ComponentPrototype<TComponent> Component<TComponent>(string? givenName = null)
            where TComponent : Component => @this.Components.Get<TComponent>(givenName);
    }

    extension(IBlueprint @this)
    {
        /// <summary>
        /// The component graph compiled into this blueprint, if it is the blueprint of an entity.
        /// </summary>
        public ComponentGraph? ComponentGraph =>
            @this.Context.TryGetValue<ComponentGraph>(out var graph) ? graph : null;
    }
}
