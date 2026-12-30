using System;
using System.Collections.Generic;
using System.Linq;
using Autofac;

namespace SimLynx.Simulation.ComponentModel.Schema;

internal sealed class ComponentSchemaDefinitionResolver(IComponentContext container)
    : IComponentSchemaDefinitionResolver
{
    public IEnumerable<IComponentSchemaDefinition> GetDefinitions(Type componentType)
    {
        if (!componentType.IsAssignableTo(typeof(Component)))
        {
            throw new ArgumentException($"Type '{componentType}' is not a component type.", nameof(componentType));
        }

        return GetDefinitionsInternal(componentType);
    }

    public IEnumerable<IComponentSchemaDefinition<TComponent>> GetDefinitions<TComponent>()
        where TComponent : Component
    {
        // IComponentSchemaDefinition<> is contravariant, so definitions for base types are also definitions for TComponent
        return GetDefinitions(typeof(TComponent)).Cast<IComponentSchemaDefinition<TComponent>>();
    }

    private IEnumerable<IComponentSchemaDefinition> GetDefinitionsInternal(Type componentType)
    {
        // skips redundant validation

        var resolveType = typeof(IEnumerable<>).MakeGenericType(
            typeof(IComponentSchemaDefinition<>).MakeGenericType(componentType)
        );
        var currentDefinitions = (IEnumerable<IComponentSchemaDefinition>)container.Resolve(resolveType); // IEnumerable is covariant, can safely cast

        if (componentType != typeof(Component))
        {
            // BaseType is safe as we already validated that this is a Component type
            currentDefinitions = GetDefinitionsInternal(componentType.BaseType!).Concat(currentDefinitions);
        }

        return currentDefinitions;
    }
}
