using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Builds the schema of a concrete <typeparamref name="TComponent"/> component type.
/// </summary>
/// <remarks>
/// One builder is created per component type and passed to the schema definitions of that type and each of its base
/// types, in order from the oldest base type to <typeparamref name="TComponent"/>. The schema contains exactly what
/// those definitions declare, in the order they declare it; component members are never discovered by reflection.
/// </remarks>
/// <typeparam name="TComponent">The concrete type of component whose schema is being built.</typeparam>
internal sealed class ComponentSchemaBuilder<TComponent> : IComponentSchemaBuilder<TComponent>
    where TComponent : Component
{
    private readonly List<StateDraft> states = [];
    private readonly List<DependencyDraft> dependencies = [];
    private IComponentSchema<TComponent>? schema;

    /// <inheritdoc/>
    public Type ComponentType => typeof(TComponent);

    /// <summary>
    /// Whether <see cref="Build"/> has been called, after which the builder can no longer be modified.
    /// </summary>
    public bool IsBuilt => schema is not null;

    /// <inheritdoc/>
    public IComponentDependencyBuilder<TDependency> Dependency<TDependency>(MemberInfo member)
    {
        var field = ValidateHandleField(member, typeof(ComponentRef<TDependency>));

        var draft = dependencies.FirstOrDefault(d => IsSameField(d.Field, field));
        if (draft is null)
        {
            dependencies.Add(draft = new DependencyDraft(this, field, typeof(TDependency)));
        }

        return new DependencyBuilder<TDependency>(draft);
    }

    /// <inheritdoc/>
    public IComponentStateBuilder<TValue, UnmanagedStateStyle> State<TValue>(MemberInfo member)
        where TValue : unmanaged => new StateBuilder<TValue, UnmanagedStateStyle>(DeclareState<TValue>(member, true));

    /// <inheritdoc/>
    public IComponentStateBuilder<TValue, ManagedStateStyle> ManagedState<TValue>(MemberInfo member)
        where TValue : notnull => new StateBuilder<TValue, ManagedStateStyle>(DeclareState<TValue>(member, false));

    private StateDraft DeclareState<TValue>(MemberInfo member, bool isUnmanaged)
        where TValue : notnull
    {
        var field = ValidateHandleField(member, typeof(InstanceState<TValue>));

        var draft = states.FirstOrDefault(s => IsSameField(s.Field, field));
        if (draft is null)
        {
            states.Add(draft = new StateDraft(this, field, typeof(TValue), isUnmanaged));
        }
        else if (draft.IsUnmanaged != isUnmanaged)
        {
            throw new ArgumentException(
                $"Field {field.DeclaringType}.{field.Name} was already declared as "
                    + $"{(draft.IsUnmanaged ? "an unmanaged" : "a managed")} state.",
                nameof(member)
            );
        }

        return draft;
    }

    /// <summary>
    /// Builds the frozen schema from everything configured on this builder.
    /// </summary>
    /// <remarks>
    /// After the first successful call, the builder can no longer be modified, and further calls return the same
    /// schema.
    /// </remarks>
    /// <returns>The component schema.</returns>
    /// <exception cref="ComponentSchemaException">If the declarations are invalid as a whole.</exception>
    public IComponentSchema<TComponent> Build()
    {
        if (schema is not null)
        {
            return schema;
        }

        var errors = states
            .GroupBy(state => (state.Field.DeclaringType, state.Tag))
            .Where(group => group.Count() > 1)
            .Select(group =>
                $"States {string.Join(", ", group.Select(s => s.Field.Name))} declared by {group.Key.DeclaringType} "
                + $"share the tag '{group.Key.Tag}'."
            )
            .ToList();
        if (errors.Count > 0)
        {
            throw new ComponentSchemaException(typeof(TComponent), errors);
        }

        return schema = new ComponentSchema<TComponent>(
            [.. states.Select(draft => draft.ToState())],
            [.. dependencies.Select(draft => draft.ToDependency())]
        );
    }

    private FieldInfo ValidateHandleField(MemberInfo member, Type handleType)
    {
        ArgumentNullException.ThrowIfNull(member, nameof(member));
        ThrowIfBuilt();

        var description = $"{member.DeclaringType}.{member.Name}";
        if (member is not FieldInfo field)
        {
            throw new ArgumentException($"Member {description} must be a field to be declared.", nameof(member));
        }

        if (field.IsStatic)
        {
            throw new ArgumentException($"Field {description} must be an instance field.", nameof(member));
        }

        if (field.DeclaringType is not { } declaringType || !typeof(TComponent).IsAssignableTo(declaringType))
        {
            throw new ArgumentException(
                $"Field {description} is not declared by {typeof(TComponent)} or one of its base types.",
                nameof(member)
            );
        }

        if (field.FieldType != handleType)
        {
            throw new ArgumentException(
                $"Field {description} is of type {field.FieldType}, but was declared as {handleType}.",
                nameof(member)
            );
        }

        return field;
    }

    // fields may be reflected from different types (e.g. a base field selected through a derived type)
    private static bool IsSameField(FieldInfo x, FieldInfo y) =>
        x.DeclaringType == y.DeclaringType && x.Module == y.Module && x.MetadataToken == y.MetadataToken;

    private void ThrowIfBuilt()
    {
        if (IsBuilt)
        {
            throw new InvalidOperationException(
                $"The schema of {typeof(TComponent)} has already been built and can no longer be modified."
            );
        }
    }

    private sealed class StateDraft(
        ComponentSchemaBuilder<TComponent> owner,
        FieldInfo field,
        Type stateType,
        bool isUnmanaged
    )
    {
        public FieldInfo Field { get; } = field;

        public bool IsUnmanaged { get; } = isUnmanaged;

        public Identifier Tag { get; set; } = new(Symbol.For(field.Name));

        public void ThrowIfBuilt() => owner.ThrowIfBuilt();

        public ComponentStateSchema ToState() => new(Field, stateType, Tag, IsUnmanaged);
    }

    private sealed class DependencyDraft(ComponentSchemaBuilder<TComponent> owner, FieldInfo field, Type dependencyType)
    {
        public FieldInfo Field { get; } = field;

        public DependencyResolutionModes Modes { get; set; } = DependencyResolutionModes.Default;

        public List<IGraphSelector> Selectors { get; } = [];

        public void ThrowIfBuilt() => owner.ThrowIfBuilt();

        public ComponentDependency ToDependency() =>
            new(
                Field,
                dependencyType,
                Modes,
                // siblings are the default search scope when none is configured
                Selectors.Count > 0
                    ? [.. Selectors]
                    : [SiblingSelector.Instance]
            );
    }

    private sealed class StateBuilder<TValue, TStyle>(StateDraft draft) : IComponentStateBuilder<TValue, TStyle>
        where TValue : notnull
        where TStyle : StateStyle
    {
        public IComponentStateBuilder<TValue, TStyle> WithTag(Identifier tag)
        {
            draft.ThrowIfBuilt();
            if (tag.IsEmpty)
            {
                throw new ArgumentException("The tag of a state must not be empty.", nameof(tag));
            }

            draft.Tag = tag;
            return this;
        }
    }

    private sealed class DependencyBuilder<TDependency>(DependencyDraft draft)
        : IComponentDependencyBuilder<TDependency>
    {
        public IComponentDependencyBuilder<TDependency> From(IGraphSelector selector)
        {
            ArgumentNullException.ThrowIfNull(selector, nameof(selector));
            draft.ThrowIfBuilt();

            draft.Selectors.Add(selector);
            return this;
        }

        public IComponentDependencyBuilder<TDependency> WithMode(
            Func<DependencyResolutionModes, DependencyResolutionModes> modesFunc
        )
        {
            ArgumentNullException.ThrowIfNull(modesFunc, nameof(modesFunc));
            draft.ThrowIfBuilt();

            draft.Modes = modesFunc(draft.Modes);
            return this;
        }
    }
}
