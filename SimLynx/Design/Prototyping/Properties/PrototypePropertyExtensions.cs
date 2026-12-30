using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace SimLynx.Design.Prototyping.Properties;

/// <summary>
/// Extension methods for prototyping properties.
/// </summary>
public static class PrototypePropertyExtensions
{
    extension<TSubject>(IPrototype<TSubject> @this)
        where TSubject : class, IPrototypeSubject
    {
        /// <summary>
        /// Gets the configuration slot for properties of this prototype's subject.
        /// </summary>
        public PrototypePropertiesConfig<TSubject> Properties =>
            @this.Config[PrototypePropertiesConfig.SlotName]?.Config as PrototypePropertiesConfig<TSubject>
            ?? throw new InvalidOperationException($"Property configuration not valid on prototype: {@this}");

        /// <summary>
        /// Gets the config for the configurable property selected by <paramref name="selector"/>.
        /// </summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="selector">Expression selecting the property or field, e.g. <c>x =&gt; x.Name</c>.</param>
        /// <returns>The property config.</returns>
        /// <exception cref="ArgumentException">If the member is not a configurable property or field.</exception>
        public IPrototypePropertyConfig<TSubject, TValue> Property<TValue>(Expression<Func<TSubject, TValue>> selector)
        {
            return @this.Properties.Property(selector);
        }
    }

    extension<TSubject>(PrototypePropertiesConfig<TSubject> @this)
    {
        /// <summary>
        /// Gets the config for the configurable property selected by <paramref name="selector"/>.
        /// </summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="selector">Expression selecting the property or field, e.g. <c>x =&gt; x.Name</c>.</param>
        /// <returns>The property config.</returns>
        /// <exception cref="ArgumentException">If the member is not a configurable property or field.</exception>
        public IPrototypePropertyConfig<TSubject, TValue> Property<TValue>(Expression<Func<TSubject, TValue>> selector)
        {
            ArgumentNullException.ThrowIfNull(selector, nameof(selector));

            var body = selector.Body is UnaryExpression { NodeType: ExpressionType.Convert } convert
                ? convert.Operand
                : selector.Body;
            if (body is not MemberExpression { Member: PropertyInfo or FieldInfo } memberExpr)
            {
                throw new ArgumentException("Selector must select a property or field.", nameof(selector));
            }

            return @this.Property(memberExpr.Member.Name) as IPrototypePropertyConfig<TSubject, TValue>
                ?? throw new ArgumentException(
                    $"Member '{memberExpr.Member.Name}' is not of type '{typeof(TValue)}'.",
                    nameof(selector)
                );
        }

        /// <summary>
        /// Gets the config for the configurable property or field named <paramref name="name"/>.
        /// </summary>
        /// <param name="name">The name of the property or field.</param>
        /// <returns>The property config.</returns>
        /// <exception cref="ArgumentException">If the member is not a configurable property or field.</exception>
        public IPrototypePropertyConfig<TSubject> Property(string name)
        {
            return @this[PrototypePropertiesConfig<TSubject>.GetPropertyIdentifier(name)]?.Config
                ?? throw new ArgumentException(
                    $"'{name}' is not a configurable property or field of '{typeof(TSubject)}'.",
                    nameof(name)
                );
        }
    }

    extension(PropertyInfo @this)
    {
        /// <summary>
        /// Indicates whether this property is configurable, meaning it can be set by a prototype.
        /// </summary>
        /// <remarks>
        /// A property is considered configurable if it has a public setter, or the behavior is explicitly defined
        /// using the <see cref="ConfigurableAttribute"/>, either on the property itself or on an interface property it
        /// implements (such as <see cref="IPrototypeSubject.Prototype"/>). An attribute on the property itself takes
        /// precedence.
        /// </remarks>
        public bool IsPrototypeConfigurable
        {
            get
            {
                var setMethod = @this.SetMethod;
                if (setMethod is null)
                {
                    return false;
                }

                var configurableAttribute =
                    @this.GetCustomAttribute<ConfigurableAttribute>(inherit: true)
                    ?? @this
                        .GetImplementedInterfaceProperties()
                        .Select(p => p.GetCustomAttribute<ConfigurableAttribute>())
                        .FirstOrDefault(a => a is not null);
                return configurableAttribute is null ? setMethod.IsPublic : configurableAttribute.Configurable;
            }
        }

        /// <summary>
        /// Gets the interface properties this property implements (implicitly or explicitly) on its reflected type.
        /// </summary>
        /// <returns>The implemented interface properties.</returns>
        public IEnumerable<PropertyInfo> GetImplementedInterfaceProperties()
        {
            var type = @this.ReflectedType ?? @this.DeclaringType;
            if (type is null || type.IsInterface)
            {
                yield break;
            }

            var accessors = new HashSet<MethodInfo>(
                @this.GetAccessors(nonPublic: true).Select(m => m.GetBaseDefinition())
            );
            foreach (var iface in type.GetInterfaces())
            {
                var map = type.GetInterfaceMap(iface);
                for (var i = 0; i < map.TargetMethods.Length; i++)
                {
                    if (!accessors.Contains(map.TargetMethods[i].GetBaseDefinition()))
                    {
                        continue;
                    }

                    var interfaceMethod = map.InterfaceMethods[i];
                    var interfaceProperty = iface
                        .GetProperties()
                        .FirstOrDefault(p => p.GetMethod == interfaceMethod || p.SetMethod == interfaceMethod);
                    if (interfaceProperty is not null)
                    {
                        yield return interfaceProperty;
                    }
                }
            }
        }
    }

    extension(FieldInfo @this)
    {
        /// <summary>
        /// Indicates whether this field is configurable, meaning it can be set by a prototype.
        /// </summary>
        /// <remarks>
        /// A field is considered configurable if it is not readonly, and either public or the behavior is explicitly
        /// defined using the <see cref="ConfigurableAttribute"/>.
        /// </remarks>
        public bool IsPrototypeConfigurable
        {
            get
            {
                if (@this.IsInitOnly)
                {
                    return false;
                }

                var configurableAttribute = @this.GetCustomAttribute<ConfigurableAttribute>(inherit: true);
                return configurableAttribute is null ? @this.IsPublic : configurableAttribute.Configurable;
            }
        }
    }

    extension(MemberInfo @this)
    {
        /// <summary>
        /// Indicates whether this member is configurable, meaning it can be set by a prototype.
        /// </summary>
        /// <remarks>
        /// A member is considered configurable if it is a property or field that is configurable, as
        /// <see cref="get_IsPrototypeConfigurable(PropertyInfo)">PropertyInfo.IsPrototypeConfigurable</see> and
        /// <see cref="get_IsPrototypeConfigurable(FieldInfo)">FieldInfo.IsPrototypeConfigurable</see>.
        /// </remarks>
        public bool IsPrototypeConfigurable =>
            @this switch
            {
                PropertyInfo p => p.IsPrototypeConfigurable,
                FieldInfo f => f.IsPrototypeConfigurable,
                _ => false,
            };
    }

    extension<T>(IMetaType<T> @this)
    {
        /// <summary>
        /// Property and field members of the underlying type that are configurable, keyed by member name.
        /// </summary>
        public IReadOnlyDictionary<string, MemberInfo> ConfigurableMembers =>
            @this.Metadata.GetOrAdd(
                PrototypePropertiesConfig.ConfigurablePropertiesKey,
                () =>
                {
                    var properties = @this
                        .Type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .Where(p => p.IsPrototypeConfigurable)
                        .Cast<MemberInfo>();
                    var fields = @this
                        .Type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .Where(f => f.IsPrototypeConfigurable)
                        .Cast<MemberInfo>();

                    return properties.Concat(fields).ToImmutableDictionary(m => m.Name);
                }
            );
    }
}
