using System;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Contexts;

/// <summary>
///     Extension methods for context prototypes.
/// </summary>
public static class ContextPrototypeExtensions
{
    extension(IPrototype @this)
    {
        /// <summary>
        ///     Gets the config holding this prototype's context prototypes.
        /// </summary>
        /// <exception cref="InvalidOperationException">If the prototype does not support context prototypes.</exception>
        public ContextsPrototypeConfig Contexts =>
            @this.Config[ContextsPrototypeConfig.SlotName]?.Config as ContextsPrototypeConfig
            ?? throw new InvalidOperationException($"Context configuration not valid on prototype: {@this}");

        /// <summary>
        ///     Gets this prototype's context prototype for the <typeparamref name="TContext"/> context type.
        /// </summary>
        /// <typeparam name="TContext">The context type.</typeparam>
        /// <returns>The context prototype.</returns>
        public ContextPrototype<TContext> Context<TContext>()
            where TContext : class, IPrototypeSubject, IBlueprintContext
        {
            return @this.Contexts.Get<TContext>();
        }
    }
}
