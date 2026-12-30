using System;
using System.Reflection;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Builds the schema of a concrete <typeparamref name="TComponent"/> component type.
/// </summary>
/// <remarks>
/// One builder is created per component type and passed to the schema definitions of that type and each of its base
/// types, in order from the oldest base type to <typeparamref name="TComponent"/>.
/// </remarks>
/// <typeparam name="TComponent">The concrete type of component whose schema is being built.</typeparam>
internal sealed class ComponentSchemaBuilder<TComponent> : IComponentSchemaBuilder<TComponent>
    where TComponent : Component
{
    /// <inheritdoc/>
    public Type ComponentType => typeof(TComponent);

    /// <inheritdoc/>
    public IComponentDependencyBuilder<TDependency> Dependency<TDependency>(MemberInfo member)
    {
        ArgumentNullException.ThrowIfNull(member, nameof(member));

        // TODO stub: record/validate the dependency declaration
        throw new NotImplementedException();
    }

    /// <summary>
    /// Builds the frozen schema from everything configured on this builder.
    /// </summary>
    /// <returns>The component schema.</returns>
    public IComponentSchema<TComponent> Build()
    {
        // TODO stub: freeze declarations into a schema
        throw new NotImplementedException();
    }
}
