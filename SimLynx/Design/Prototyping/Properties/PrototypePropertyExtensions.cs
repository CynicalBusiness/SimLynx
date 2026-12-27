using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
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
            @this[PrototypePropertiesConfig.SlotName]?.Config as PrototypePropertiesConfig<TSubject>
            ?? throw new InvalidOperationException($"Property configuration not valid on prototype: {@this}");
    }

    extension(PropertyInfo @this)
    {
        /// <summary>
        /// Indicates whether this property is configurable, meaning it can be set by a prototype.
        /// </summary>
        /// <remarks>
        /// A property is considered configurable if it has a public setter, or the behavior is explicitly defined
        /// using the <see cref="ConfigurableAttribute"/>.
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

                var configurableAttribute = @this.GetCustomAttribute<ConfigurableAttribute>(inherit: true);
                return configurableAttribute is null ? setMethod.IsPublic : configurableAttribute.Configurable;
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
