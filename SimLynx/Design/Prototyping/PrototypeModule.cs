using System;
using Autofac;
using Autofac.Core;
using Autofac.Features.ResolveAnything;
using SimLynx.Design.Prototyping.Blueprints;
using SimLynx.Simulation;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Module to register prototyping services (such as creating a registry) for a particular subject type.
/// </summary>
/// <typeparam name="TBaseSubject">The base type of the subject for which this module is registering prototyping services.</typeparam>
public class PrototypeModule<TBaseSubject> : Module
    where TBaseSubject : class, IPrototypeSubject
{
    private static readonly string[] InjectableProps = [nameof(IPrototype.Base), nameof(IPrototype.IsAbstract)];

    /// <summary>
    ///     The tag associated with this module.
    /// </summary>
    public Symbol Tag { get; init; } = Symbol.For(typeof(TBaseSubject).Name);

    /// <summary>
    ///     Key used to register the concrete prototype in the container.
    /// </summary>
    public Symbol ImplementationKey { get; } = new Symbol($"PrototypeImpl<{typeof(TBaseSubject)}>");

    /// <summary>
    ///     The concrete prototype, as a generic type definition.
    /// </summary>
    public Type PrototypeImpl
    {
        get;
        init
        {
            if (!value.IsGenericTypeDefinition || !value.IsGenericTypeOf(typeof(IPrototype<>)))
            {
                throw new ArgumentException(
                    $"The provided type '{value}' must be a generic type definition that implements IPrototype<>."
                );
            }

            try
            {
                value.MakeGenericType(typeof(TBaseSubject));
            }
            catch (Exception ex)
            {
                throw new ArgumentException(
                    $"The provided type '{value}' must have exactly one generic type argument that is assignable from {typeof(TBaseSubject)}.",
                    ex
                );
            }

            field = value;
        }
    } = typeof(Prototype<>);

    /// <inheritdoc/>
    protected override void Load(ContainerBuilder builder)
    {
        // the prototype implementation
        builder
            .RegisterGeneric(PrototypeImpl)
            .Keyed(ImplementationKey, typeof(IPrototype<>))
            .PropertiesParameterized(InjectableProps)
            .InstancePerDependency();

        // concrete subject types, so blueprints can resolve subjects without explicit registrations
        builder.RegisterSource(
            new AnyConcreteTypeNotAlreadyRegisteredSource(type =>
                type.IsClass && !type.IsAbstract && typeof(TBaseSubject).IsAssignableFrom(type)
            )
        );

        // the registry
        builder
            .RegisterType<PrototypeRegistry<TBaseSubject>>()
            .As<IPrototypeRegistry<TBaseSubject>>()
            .Keyed<IPrototypeRegistry<TBaseSubject>>(ImplementationKey)
            .Keyed<IPrototypeRegistry>(Tag)
            .WithParameter(TypedParameter.From(Tag))
            .WithParameter(
                new ResolvedParameter(
                    (pi, ctx) => pi.ParameterType.IsAssignableTo(typeof(PrototypeResolver<TBaseSubject>)),
                    (pi, ctx) =>
                        new PrototypeResolver<TBaseSubject>(
                            ctx.Resolve<IComponentContext>(), // the lifetime scope; `ctx` itself must not be stored
                            ImplementationKey
                        )
                )
            )
            .InstancePerDesign();

        // blueprint catalog
        builder
            .Register(
                (ctx) =>
                {
                    // compile with the resolving lifetime scope rather than the transient resolve context
                    var scope = ctx.Resolve<ILifetimeScope>();
                    return ctx.ResolveKeyed<IPrototypeRegistry<TBaseSubject>>(ImplementationKey)
                        .Compile(new BlueprintCompileRequest(scope));
                }
            )
            .As<IBlueprintCatalog<TBaseSubject>>()
            .Keyed<IBlueprintCatalog>(Tag)
            .InstancePerSimulation();
    }
}
