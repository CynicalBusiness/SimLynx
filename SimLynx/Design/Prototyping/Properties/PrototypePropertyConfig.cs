using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Autofac;
using Autofac.Core;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Properties;

/// <summary>
/// Static helper methods for creating prototype property configs.
/// </summary>
public static class PrototypePropertyConfig
{
    /// <summary>
    /// Creates a new <see cref="IPrototypePropertyConfig{TSubject}"/> for the given <paramref name="slot"/>.
    /// </summary>
    /// <typeparam name="TSubject">The type of the subject containing the property.</typeparam>
    /// <param name="slot">The property slot for the prototype property.</param>
    /// <param name="container">The Autofac container used to resolve dependencies of the property config.</param>
    /// <returns>A new property config for the given slot.</returns>
    /// <exception cref="ArgumentException">If the slot's member is not a configurable member of the subject.</exception>
    public static IPrototypePropertyConfig<TSubject> Create<TSubject>(
        PrototypePropertySlot<TSubject> slot,
        IComponentContext container
    )
    {
        var (isConfigurable, declaringType, valueType) = slot.Member switch
        {
            PropertyInfo p => (p.IsPrototypeConfigurable, p.DeclaringType, p.PropertyType),
            FieldInfo f => (f.IsPrototypeConfigurable, f.DeclaringType, f.FieldType),
            _ => throw new ArgumentException($"Member '{slot.Member.Name}' is not a property or field.", nameof(slot)),
        };
        if (!isConfigurable)
        {
            throw new ArgumentException(
                $"Member '{slot.Member.Name}' is not a configurable property or field.",
                nameof(slot)
            );
        }

        if (!declaringType!.IsAssignableFrom(typeof(TSubject)))
        {
            throw new ArgumentException(
                $"Member '{slot.Member.Name}' is not a member of type '{typeof(TSubject)}'.",
                nameof(slot)
            );
        }

        var configType = typeof(PrototypePropertyConfig<,>).MakeGenericType(typeof(TSubject), valueType);
        return (IPrototypePropertyConfig<TSubject>)Activator.CreateInstance(configType, slot, container)!;
    }
}

/// <summary>
/// Prototype config for a class property of a prototype-able <typeparamref name="TValue"/> property of the subject.
/// </summary>
/// <typeparam name="TSubject">The type of the subject for which this config is being applied.</typeparam>
/// <typeparam name="TValue">The type value of the property</typeparam>
public class PrototypePropertyConfig<TSubject, TValue>
    : ValuePrototypeConfigBase<TValue>,
        IPrototypePropertyConfig<TSubject, TValue>
{
    private readonly PropertiesSlot propertiesSlot;

    /// <inheritdoc cref="PrototypePropertyConfig{TSubject, TValue}"/>
    /// <param name="slot">The property slot for the prototype property.</param>
    /// <param name="container">The Autofac container used to resolve the property config.</param>
    public PrototypePropertyConfig(PrototypePropertySlot<TSubject> slot, IComponentContext container)
        : base(slot)
    {
        Member = slot.Member;
        propertiesSlot = new(this, container);
    }

    /// <inheritdoc/>
    public MemberInfo Member { get; }

    /// <inheritdoc/>
    public PrototypePropertiesConfig<TValue> Properties => propertiesSlot.Config;

    /// <inheritdoc/>
    public Type SubjectType => typeof(TSubject);

    /// <inheritdoc/>
    public override bool Apply(IBlueprintBuilder builder)
    {
        return builder is IBlueprintBuilder<TSubject> typedBuilder && Apply(typedBuilder);
    }

    /// <inheritdoc/>
    public virtual bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        // snapshot all state up front; handlers must not read this config after compilation
        var hasValueFactory = ValueFactory is not null;
        var hasConfigurations = HasConfigurations || PostConfigurations.Count > 0;
        var hasProperties = propertiesSlot.HasConfig;

        if (Member.IsRequired && !hasValueFactory)
        {
            // required properties *must* explicitly provide a value; without one, nothing is applied and subject
            // creation fails as it would without a prototype (see also Validate)
            return false;
        }

        if (Member is PropertyInfo property && property.IsNativeRequired)
        {
            // Autofac tries to handle "native required" properties, so we inject the default so Autofac doesn't
            // complain about that property (since we're setting it after creation)
            builder.ConfigurePreCreate(config =>
                config.AddParameters(new NamedPropertyParameter(property.Name, default(TValue)!))
            );
        }

        if (!hasValueFactory && !hasConfigurations && !hasProperties)
        {
            return false;
        }

        var read = CompileRead();
        var write = CompileWrite();

        if (hasConfigurations)
        {
            // the combined configuration round-trips the value through the member (see GetAccessExpressions), so
            // invoking it with the subject as context also writes the final value to the subject
            var valueFactory = ValueFactory ?? (context => read(context));
            var configure = CombineConfigurations();
            builder.ConfigurePostCreate((config, subject) => configure(valueFactory(subject), subject));
        }
        else if (ValueFactory is { } valueFactory)
        {
            builder.ConfigurePostCreate((config, subject) => write(valueFactory(subject), subject));
        }

        if (hasProperties)
        {
            // nested property configs are applied to the (existing) member value after it has been set, by running
            // the nested configs' post-create handlers against it. No nested instance is created.
            var nestedDraft = new Blueprint<TValue>.Draft(
                this.Prototype!,
                builder.Container,
                _ => throw new InvalidOperationException("Nested property blueprints do not create instances.")
            );
            propertiesSlot.Config.Apply(nestedDraft);
            var nestedHandlers = nestedDraft.PostCreateHandlers.ToArray();

            builder.ConfigurePostCreate(
                (config, subject) =>
                {
                    var value = read(subject);
                    foreach (var handler in nestedHandlers)
                    {
                        handler(config, value);
                    }
                    write(value, subject); // write back for value types
                }
            );
        }

        return true;
    }

    private IValuePrototypeConfig<TValue>.Provider CompileRead()
    {
        var contextParamExpr = Expression.Parameter(typeof(object), "context");
        var exprs = GetAccessExpressions(contextParamExpr);
        return Expression
            .Lambda<IValuePrototypeConfig<TValue>.Provider>(
                Expression.Block(exprs.Variables, [.. exprs.Init, exprs.Read]),
                contextParamExpr
            )
            .Compile();
    }

    private IValuePrototypeConfig<TValue>.Configuration CompileWrite()
    {
        var valueParamExpr = Expression.Parameter(typeof(TValue), "value");
        var contextParamExpr = Expression.Parameter(typeof(object), "context");
        var exprs = GetAccessExpressions(contextParamExpr);
        return Expression
            .Lambda<IValuePrototypeConfig<TValue>.Configuration>(
                Expression.Block(exprs.Variables, [.. exprs.Init, Expression.Assign(exprs.Write, valueParamExpr)]),
                valueParamExpr,
                contextParamExpr
            )
            .Compile();
    }

    /// <inheritdoc/>
    public override void Validate()
    {
        base.Validate();

        if (Member.IsRequired && !HasValue)
        {
            throw new InvalidOperationException(
                $"Property '{Member.Name}' of type '{typeof(TSubject).FullName}' is required and must be configured."
            );
        }

        if (propertiesSlot.HasConfig)
        {
            propertiesSlot.Config.Validate();
        }
    }

    /// <inheritdoc/>
    /// <remarks>Also clears the nested <see cref="Properties"/> configs, if any.</remarks>
    public override void Clear()
    {
        base.Clear();
        if (propertiesSlot.HasConfig)
        {
            propertiesSlot.Config.Clear();
        }
    }

    /// <inheritdoc/>
    /// <remarks>Also copies the nested <see cref="Properties"/> configs, if any.</remarks>
    public override void CopyTo(IPrototypeConfig other)
    {
        base.CopyTo(other);
        if (propertiesSlot.HasConfig && other is IPrototypePropertyConfig otherProperty)
        {
            propertiesSlot.Config.CopyTo(otherProperty.Properties);
        }
    }

    /// <inheritdoc/>
    protected override bool TryGetDefaultFactory(
        [MaybeNullWhen(false)] out IValuePrototypeConfig<TValue>.Provider provider
    )
    {
        if (Member.IsRequired)
        {
            // required properties *must* explicitly provide a value
            provider = null;
            return false;
        }

        return base.TryGetDefaultFactory(out provider);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// For property configs, the <c>context</c> of value factories and configurations is always the subject instance
    /// whose member is being configured; the member is read from and written to it.
    /// </remarks>
    protected override AccessExpressions GetAccessExpressions(ParameterExpression contextExpr)
    {
        var subjectExpr = Expression.Variable(typeof(TSubject), "subject");
        var assignSubjectExpr = Expression.Assign(subjectExpr, Expression.Convert(contextExpr, typeof(TSubject)));
        var accessExpr = Member switch
        {
            PropertyInfo property => Expression.Property(subjectExpr, property),
            FieldInfo field => Expression.Field(subjectExpr, field),
            _ => throw new InvalidOperationException("Unexpected member type"),
        };

        return new(accessExpr) { Variables = [subjectExpr], Init = [assignSubjectExpr] };
    }

    internal class PropertiesSlot(IPrototypeConfig parent, IComponentContext container)
        : PrototypeConfigSlotBase<PrototypePropertiesConfig<TValue>>(PrototypePropertiesConfig.SlotName, parent)
    {
        protected override PrototypePropertiesConfig<TValue> CreateConfig() =>
            new(this, container.Resolve<IMetaType<TValue>>(), container);
    }
}
