using System;
using SimLynx.Design.Prototyping;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation.ComponentModel.Graphs;

namespace SimLynx.Simulation.ComponentModel.Prototyping;

/// <summary>
/// Static helpers for <see cref="ComponentGraphConfig{TEntity}"/>.
/// </summary>
public static class ComponentGraphConfig
{
    /// <summary>
    /// The slot name of the component graph config.
    /// </summary>
    public static readonly Identifier SlotName = "component_graph";
}

/// <summary>
/// Prototype config which makes a <typeparamref name="TEntity"/> entity prototype compile its
/// <see cref="ComponentGraph"/> into its blueprint's context.
/// </summary>
/// <remarks>
/// <para>
/// Registered as an eager slot, so every entity prototype has one and compiles a graph, even without any child
/// components. It has nothing to configure itself.
/// </para>
/// <para>
/// When applied to an entity's (top-level) build, it adds a component graph draft to the build's context if there is
/// none yet, and contributes its own prototype as a layer of the root node. As base prototypes' configs are replayed
/// first, every entity prototype in the inheritance chain contributes, oldest first. The draft is compiled into the
/// final graph once, when the blueprint is built (see <see cref="IBlueprintContextDraft"/>).
/// </para>
/// <para>
/// It also hooks assembling the entity's <see cref="ComponentTree"/> into the blueprint's instance creation, so every
/// entity created from the blueprint comes with its complete, initialized component tree.
/// </para>
/// </remarks>
/// <typeparam name="TEntity">The type of entity.</typeparam>
/// <param name="slot">The slot this config is associated with.</param>
public class ComponentGraphConfig<TEntity>(IPrototypeConfigSlot slot) : PrototypeConfigBase<TEntity>(slot)
    where TEntity : Entity
{
    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder<TEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        // only an entity's own build has a graph; a nested build (e.g. an owned entity) is part of its owner's graph
        if (
            !builder.Context.TryGetValue<PrototypeContext>(out var level)
            || !level.IsRoot
            || this.Prototype is not IComponentPrototype prototype
        )
        {
            return false;
        }

        if (!builder.Context.TryGetValue<ComponentGraphDraft>(out var draft))
        {
            // the first contributor also hooks assembling the entity's component tree into instance creation
            builder.Context.Set(draft = new ComponentGraphDraft());
            builder.ConfigurePreCreate(ComponentTreeAssembler.Begin);
            builder.ConfigurePostCreate(ComponentTreeAssembler.Complete);
        }

        draft.Root.AddLayer(prototype);
        return true;
    }
}
