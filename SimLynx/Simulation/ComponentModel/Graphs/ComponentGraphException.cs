using System;
using System.Collections.Generic;
using System.Linq;
using SimLynx.Design.Prototyping;

namespace SimLynx.Simulation.ComponentModel.Graphs;

/// <summary>
/// Exception thrown when the component graph of an entity prototype cannot be compiled.
/// </summary>
public class ComponentGraphException : PrototypeCompilationException
{
    /// <summary>
    /// Creates a new exception for the given entity <paramref name="prototype"/> and <paramref name="errors"/>.
    /// </summary>
    /// <param name="prototype">The entity prototype whose component graph is invalid.</param>
    /// <param name="errors">Every error found while compiling the graph.</param>
    /// <param name="innerException">The first exception which caused an error, if any.</param>
    public ComponentGraphException(IPrototype prototype, IEnumerable<string> errors, Exception? innerException = null)
        : this(prototype, [.. errors], innerException) { }

    private ComponentGraphException(IPrototype prototype, string[] errors, Exception? innerException)
        : base(prototype, FormatMessage(prototype, errors), innerException!)
    {
        Errors = errors;
    }

    /// <summary>
    /// Every error found while compiling the graph.
    /// </summary>
    public IReadOnlyList<string> Errors { get; }

    private static string FormatMessage(IPrototype prototype, string[] errors) =>
        $"Invalid component graph for {prototype}:" + string.Concat(errors.Select(e => $"{Environment.NewLine} - {e}"));
}
