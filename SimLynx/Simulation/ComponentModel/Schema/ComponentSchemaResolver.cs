using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using SimLynx.Simulation.ComponentModel.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Compiles and caches the schemas of component types, from their members discovered by convention and the schema
/// definitions of each type in their hierarchy.
/// </summary>
/// <remarks>
/// Schemas are compiled lazily, once per component type for the lifetime of this resolver (once per design).
/// </remarks>
internal sealed class ComponentSchemaResolver(IComponentSchemaDefinitionResolver definitionResolver)
    : IComponentSchemaResolver
{
    private static readonly MethodInfo compileMethod = typeof(ComponentSchemaResolver).GetMethod(
        nameof(Compile),
        BindingFlags.NonPublic | BindingFlags.Instance
    )!;

    private readonly ConcurrentDictionary<Type, Lazy<IComponentSchema>> schemas = new();

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">If <paramref name="componentType"/> is not a closed component type.</exception>
    /// <exception cref="ComponentSchemaException">If the schema is invalid or a schema definition fails.</exception>
    public IComponentSchema GetSchema(Type componentType)
    {
        ArgumentNullException.ThrowIfNull(componentType, nameof(componentType));
        if (!ComponentsConfig.IsValidComponentType(componentType))
        {
            throw new ArgumentException($"Type '{componentType}' is not a component type.", nameof(componentType));
        }

        return schemas.GetOrAdd(componentType, type => new(() => CompileDynamic(type))).Value;
    }

    /// <summary>
    /// Gets the schema for the <typeparamref name="TComponent"/> component type.
    /// </summary>
    public IComponentSchema<TComponent> GetSchema<TComponent>()
        where TComponent : Component => (IComponentSchema<TComponent>)GetSchema(typeof(TComponent));

    private IComponentSchema CompileDynamic(Type componentType)
    {
        try
        {
            return (IComponentSchema)compileMethod.MakeGenericMethod(componentType).Invoke(this, null)!;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw; // unreachable
        }
    }

    private IComponentSchema<TComponent> Compile<TComponent>()
        where TComponent : Component
    {
        var builder = new ComponentSchemaBuilder<TComponent>();

        foreach (var definition in definitionResolver.GetDefinitions<TComponent>())
        {
            try
            {
                definition.Configure(builder);
            }
            catch (Exception ex) when (ex is not ComponentSchemaException)
            {
                throw new ComponentSchemaException(
                    typeof(TComponent),
                    [$"Schema definition {definition.GetType()} failed: {ex.Message}"],
                    ex
                );
            }
        }

        return builder.Build();
    }
}

/// <summary>
/// Resolver for the <typeparamref name="TComponent"/> component schema, backed by the shared
/// <see cref="IComponentSchemaResolver"/> so each schema is only compiled once.
/// </summary>
/// <typeparam name="TComponent">The type of the component.</typeparam>
internal sealed class ComponentSchemaResolver<TComponent>(IComponentSchemaResolver resolver)
    : IComponentSchemaResolver<TComponent>
    where TComponent : Component
{
    /// <inheritdoc/>
    public IComponentSchema<TComponent> GetSchema() =>
        (IComponentSchema<TComponent>)resolver.GetSchema(typeof(TComponent));
}
