using System;
using System.Reflection;
using Autofac;

namespace SimLynx.Design.Prototyping.Properties;

/// <summary>
/// Slot which holds a property config for a configurable property of a <typeparamref name="TSubject"/> subject type.
/// </summary>
/// <typeparam name="TSubject">The type of the subject that this property slot is associated with.</typeparam>
/// <param name="member">The member info of the field/property that this slot represents.</param>
/// <param name="parent">The parent prototype config that this property slot belongs to.</param>
/// <param name="container">The Autofac container used to resolve the property config.</param>
public class PrototypePropertySlot<TSubject>(MemberInfo member, IPrototypeConfig parent, IComponentContext container)
    : PrototypeConfigSlotBase<IPrototypePropertyConfig<TSubject>>.FromContainer(
        member switch
        {
            PropertyInfo p => p.IsPrototypeConfigurable
                ? p.Name
                : throw new ArgumentException($"Property '{p.Name}' is not a configurable property.", nameof(member)),
            FieldInfo f => f.IsPrototypeConfigurable
                ? f.Name
                : throw new ArgumentException($"Field '{f.Name}' is not a configurable field.", nameof(member)),
            _ => throw new ArgumentException($"Member '{member.Name}' is not a property or field.", nameof(member)),
        }, // there's enough syntax sugar here to fill one's daily calorie intake (though I'd love to know how many lines this saves)
        parent,
        container
    )
{
    /// <summary>
    /// The member the config in this slot will configure.
    /// </summary>
    public MemberInfo Member { get; } = member;
}
