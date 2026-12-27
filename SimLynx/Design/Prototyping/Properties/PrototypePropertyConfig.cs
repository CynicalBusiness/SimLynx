using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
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
    /// <returns>A new property config for the given slot.</returns>
    /// <exception cref="ArgumentException"></exception>
    public static IPrototypePropertyConfig<TSubject> Create<TSubject>(PrototypePropertySlot<TSubject> slot)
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
        return (IPrototypePropertyConfig<TSubject>)Activator.CreateInstance(configType, slot)!;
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
    public virtual bool Apply(IBlueprintBuilder<TSubject> builder)
    {
        var contextParamExpr = Expression.Parameter(typeof(TSubject), "context");
        Lazy<AccessExpressions> exprs = new(() => GetAccessExpressions(contextParamExpr));
        Lazy<IValuePrototypeConfig<TValue>.Provider> readValueFunc = new(() =>
            Expression.Lambda<IValuePrototypeConfig<TValue>.Provider>(exprs.Value.Read, contextParamExpr).Compile()
        );
        Lazy<IValuePrototypeConfig<TValue>.Configuration> writeValueFunc = new(() =>
        {
            var valueParamExpr = Expression.Parameter(typeof(TValue), "value");
            return Expression
                .Lambda<IValuePrototypeConfig<TValue>.Configuration>(
                    Expression.Assign(exprs.Value.Write, valueParamExpr),
                    valueParamExpr,
                    contextParamExpr
                )
                .Compile();
        });

        if (Member is PropertyInfo property && property.IsNativeRequired)
        {
            // Autofac tries to handle "native required" properties, so we inject the default
            // so Autofac doesn't complain about that property (since we're handling it)
            builder.Parameters.Add(new NamedPropertyParameter(property.Name, default!));
        }

        if (Member.IsRequired)
        {
            // required properties *must* explicitly provide a value

            if (!this.TryCreateProvider(out var factory))
            {
                return false;
            }

            builder.ConfigureAfterCreate((context, subject) => factory(context));
        }
        else
        {
            // for non-required properties, we only step on the existing value if one is explicitly provided by the config
            var valueFactory = ValueFactory ?? readValueFunc.Value;

            var configsFunc = CombineConfigurations();
            builder.ConfigureAfterCreate((context, subject) => configsFunc(valueFactory(subject)));
        }

        if (propertiesSlot.HasConfig)
        {
            // we "cheat" the blueprint a little here by pre-making the instance and just ignoring the "new instance" the blueprint would normally create
            // the AL lets us lazily push the value during our own blueprint's creation time

            var valueStorage = new AsyncLocal<TValue>();
            var propertiesBuilder = new Blueprint<TValue>.Draft(
                this.Prototype!,
                (blueprint, config) => valueStorage.Value!
            );

            propertiesSlot.Config.Apply(propertiesBuilder);
            var propertiesBlueprint = propertiesBuilder.Build();

            builder.ConfigureAfterCreate(
                (context, subject) =>
                {
                    valueStorage.Value = readValueFunc.Value.Invoke(subject);

                    var newValue = propertiesBlueprint.CreateInstance(context.Container);
                    writeValueFunc.Value.Invoke(newValue, subject);
                }
            );
        }

        return true;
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
    protected override AccessExpressions GetAccessExpressions(ParameterExpression contextExpr)
    {
        // TODO this currently just assumes the context object will be the subject.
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
        : PrototypeConfigSlotBase<PrototypePropertiesConfig<TValue>>.FromContainer(
            PrototypePropertiesConfig.SlotName,
            parent,
            container
        ) { }
}
