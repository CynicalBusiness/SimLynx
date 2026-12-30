using System;
using System.Collections.Generic;
using System.Linq;

namespace SimLynx.Simulation.ComponentModel.Schema;

/// <summary>
/// Exception thrown when the schema of a component type is invalid or could not be compiled.
/// </summary>
public class ComponentSchemaException : Exception
{
    /// <summary>
    /// Creates a new exception for the given <paramref name="componentType"/> and <paramref name="errors"/>.
    /// </summary>
    /// <param name="componentType">The component type whose schema is invalid.</param>
    /// <param name="errors">Every error found while compiling the schema.</param>
    /// <param name="innerException">The exception that caused this one, if any.</param>
    public ComponentSchemaException(Type componentType, IEnumerable<string> errors, Exception? innerException = null)
        : this(componentType, [.. errors], innerException) { }

    private ComponentSchemaException(Type componentType, string[] errors, Exception? innerException)
        : base(FormatMessage(componentType, errors), innerException)
    {
        ComponentType = componentType;
        Errors = errors;
    }

    /// <summary>
    /// The component type whose schema is invalid.
    /// </summary>
    public Type ComponentType { get; }

    /// <summary>
    /// Every error found while compiling the schema.
    /// </summary>
    public IReadOnlyList<string> Errors { get; }

    private static string FormatMessage(Type componentType, string[] errors) =>
        $"Invalid schema for component type {componentType}:"
        + string.Concat(errors.Select(error => $"{Environment.NewLine} - {error}"));
}
