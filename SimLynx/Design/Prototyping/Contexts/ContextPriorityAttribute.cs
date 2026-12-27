using System;
using System.Collections.Concurrent;
using System.Reflection;
using SimLynx.Core;

namespace SimLynx.Design.Prototyping.Contexts;

/// <summary>
///     Sets the priority of a context type, which orders context prototypes of different context types: higher
///     priorities are resolved first. Equal priorities keep the order in which the context types first appear in the
///     prototype's inheritance chain (oldest prototype first).
/// </summary>
/// <remarks>
///     Each context type is resolved fully (across the whole inheritance chain) before the next, so a context whose
///     prototype depends on another context's final value should have a lower priority than that context.
///     <br/>
///     The priority is a property of the context <em>type</em> so that it is consistent across every prototype that
///     configures it.
/// </remarks>
/// <param name="priority">The priority; see <see cref="Priorities"/>.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class ContextPriorityAttribute(sbyte priority) : Attribute
{
    private static readonly ConcurrentDictionary<Type, sbyte> cache = new();

    /// <summary>
    ///     Gets the priority of the given context type, or <see cref="Priorities.Default"/> if it has no
    ///     <see cref="ContextPriorityAttribute"/>.
    /// </summary>
    /// <param name="contextType">The context type.</param>
    /// <returns>The priority of the context type.</returns>
    public static sbyte GetPriority(Type contextType) =>
        cache.GetOrAdd(
            contextType,
            static type => type.GetCustomAttribute<ContextPriorityAttribute>(inherit: true)?.Priority
                ?? Priorities.Default
        );

    /// <summary>
    ///     The priority of the context type.
    /// </summary>
    public sbyte Priority { get; } = priority;
}
