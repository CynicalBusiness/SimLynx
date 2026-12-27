using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace SimLynx.Design.Prototyping;

/// <summary>
///     Standard base implementation for a <see cref="IValuePrototypeConfig{TValue}"/> that configures a
///     <typeparamref name="TValue"/>.
/// </summary>
/// <typeparam name="TValue">The type of the value being configured.</typeparam>
public abstract class ValuePrototypeConfigBase<TValue>(IPrototypeConfigSlot slot)
    : PrototypeConfigBase(slot),
        IValuePrototypeConfig<TValue>
{
    /// <summary>
    ///     The configurations to apply to the value created by this configuration.
    /// </summary>
    public ImmutableList<IValuePrototypeConfig<TValue>.Configuration> Configurations { get; private set; } = [];

    /// <summary>
    ///     Post-configurations to apply after all other configurations have been applied to the value created by this
    ///     configuration.
    /// </summary>
    public ImmutableList<IValuePrototypeConfig<TValue>.Configuration> PostConfigurations { get; private set; } = [];

    /// <inheritdoc/>
    public virtual IValuePrototypeConfig<TValue>.Provider? ValueFactory
    {
        get;
        set
        {
            field = value;
            if (value is not null)
            {
                IsReset = true;
            }
        }
    }

    /// <inheritdoc/>
    public virtual Type ValueType => typeof(TValue);

    /// <inheritdoc/>
    public bool HasValue => ValueFactory is not null;

    /// <inheritdoc/>
    public bool HasConfigurations => Configurations.Count > 0;

    /// <inheritdoc/>
    public override void Clear()
    {
        base.Clear();
        ValueFactory = null;
        Configurations = [];
        PostConfigurations = [];
    }

    /// <inheritdoc/>
    public void Configure(IValuePrototypeConfig<TValue>.Configuration configuration)
    {
        Configurations = Configurations.Add(configuration);
    }

    /// <inheritdoc/>
    public void PostConfigure(IValuePrototypeConfig<TValue>.Configuration configuration)
    {
        PostConfigurations = PostConfigurations.Add(configuration);
    }

    /// <inheritdoc/>
    public virtual bool TryCreateFactory([MaybeNullWhen(false)] out IValuePrototypeConfig<TValue>.Provider factory)
    {
        factory = ValueFactory;
        return factory is not null || TryGetDefaultFactory(out factory);
    }

    /// <inheritdoc/>
    public virtual IValuePrototypeConfig<TValue>.Configuration CombineConfigurations()
    {
        if (Configurations.Count == 0 && PostConfigurations.Count == 0)
        {
            return static (value, _) => value;
        }

        var currentParamExpr = Expression.Parameter(typeof(TValue), "current");
        var contextParamExpr = Expression.Parameter(typeof(object), "context");
        var exprs = GetAccessExpressions(contextParamExpr);

        var blockExpr = GetConfigurationBlock(exprs, currentParamExpr, contextParamExpr);

        return Expression
            .Lambda<IValuePrototypeConfig<TValue>.Configuration>(blockExpr, currentParamExpr, contextParamExpr)
            .Compile();
    }

    /// <inheritdoc/>
    public override void CopyTo(IPrototypeConfig other)
    {
        base.CopyTo(other);

        if (other is IValuePrototypeConfig<TValue> target)
        {
            if (ValueFactory is not null)
            {
                target.ValueFactory = ValueFactory;
            }

            foreach (var c in Configurations)
            {
                target.Configure(c);
            }
            foreach (var c in PostConfigurations)
            {
                target.PostConfigure(c);
            }
        }
    }

    /// <summary>
    ///     Attempts to get a default value factory for the configured value type.
    /// </summary>
    /// <param name="provider">The default value factory if available; otherwise, null.</param>
    /// <returns>True if a default value factory is available; otherwise, false.</returns>
    protected virtual bool TryGetDefaultFactory(
        [MaybeNullWhen(false)] out IValuePrototypeConfig<TValue>.Provider provider
    )
    {
        var type = typeof(TValue);
        if (type.IsValueType || type.IsDeclaredNullable)
        {
            provider = static (_) => default!;
            return true;
        }

        ConstructorInfo? ctor;
        if (type.IsClass && !type.IsAbstract && (ctor = type.GetConstructor(Type.EmptyTypes)) is not null)
        {
            provider = (_) => (TValue)ctor.Invoke([]);
            return true;
        }

        provider = null;
        return false;
    }

    /// <summary>
    ///     Gets the expression which invokes a <paramref name="configuration"/> function to produce the next
    ///     configuration value for the value resolved by the <paramref name="currentExpr"/> under the context
    ///     represented by <paramref name="contextExpr"/>.
    /// </summary>
    /// <param name="configuration">The configuration to apply.</param>
    /// <param name="currentExpr">The expression representing the current value.</param>
    /// <param name="contextExpr">The expression representing the configuration context.</param>
    /// <returns>The expression that applies the configuration.</returns>
    protected virtual Expression GetConfigurationExpression(
        IValuePrototypeConfig<TValue>.Configuration configuration,
        Expression currentExpr,
        ParameterExpression contextExpr
    )
    {
        return Expression.Invoke(Expression.Constant(configuration), currentExpr, contextExpr);
    }

    /// <summary>
    ///     Gets the pair of expressions used to read and write the value being configured into some storage.
    /// </summary>
    /// <remarks>
    ///     For each configuration, the read expression can be used to access the current value, and the write
    ///     expression can be used to assign the result.
    /// </remarks>
    /// <param name="contextExpr">The expression representing the configuration context.</param>
    /// <returns>An <see cref="AccessExpressions"/> instance containing relevant expressions.</returns>
    protected virtual AccessExpressions GetAccessExpressions(ParameterExpression contextExpr)
    {
        var varExpr = Expression.Variable(typeof(TValue), "value");
        return new(varExpr) { Variables = [varExpr] };
    }

    /// <summary>
    ///     Gets an enumeration of expressions that will apply the configurations in this config.
    /// </summary>
    /// <remarks>
    ///     The resulting enumeration will first contain any initialization expressions needed to set up the
    ///     property/value being configured, then the assignment of <paramref name="currentExpr"/> as the initial
    ///     value, followed by an expression for each configuration (and post-configuration) that applies the
    ///     expression from <see cref="GetConfigurationExpression"/>. The targeted property is round-tripped through
    ///     each time to ensure any getter/setter logic runs.
    /// </remarks>
    /// <param name="exprs">The access expressions for the value being configured.</param>
    /// <param name="currentExpr">The expression representing the initial value.</param>
    /// <param name="contextExpr">The expression representing the configuration context.</param>
    /// <returns>An enumeration of expressions that apply the configurations.</returns>
    protected virtual IEnumerable<Expression> GetConfigurationExpressions(
        AccessExpressions exprs,
        Expression currentExpr,
        ParameterExpression contextExpr
    )
    {
        foreach (var exp in exprs.Init)
        {
            yield return exp;
        }

        yield return Expression.Assign(exprs.Write, currentExpr);

        foreach (var configuration in Configurations.Concat(PostConfigurations))
        {
            yield return Expression.Assign(
                exprs.Write,
                GetConfigurationExpression(configuration, exprs.Read, contextExpr)
            );
        }

        yield return exprs.Read; // one last round-trip to the read expression to ensure the value is returned from the block after a read
    }

    /// <summary>
    ///     Gets a block expression that applies the configurations in this config to the value being configured.
    /// </summary>
    /// <remarks>
    ///     Essentially compiles <see cref="GetConfigurationExpressions"/> expressions into a block with any variables
    ///     defined in <paramref name="exprs"/>.
    /// </remarks>
    /// <param name="exprs">The access expressions for the value being configured.</param>
    /// <param name="currentExpr">The expression representing the initial value.</param>
    /// <param name="contextExpr">The expression representing the configuration context.</param>
    /// <returns>A block expression that applies the configurations.</returns>
    protected virtual BlockExpression GetConfigurationBlock(
        AccessExpressions exprs,
        Expression currentExpr,
        ParameterExpression contextExpr
    )
    {
        return Expression.Block(exprs.Variables, GetConfigurationExpressions(exprs, currentExpr, contextExpr));
    }

    /// <summary>
    ///     Represents the access expressions for a configured value, including the read and write expressions,
    ///     any variables, and any initialization expressions.
    /// </summary>
    /// <param name="Read">The expression used to read the current value.</param>
    /// <param name="Write">The expression used to write the new value.</param>
    protected record class AccessExpressions(Expression Read, Expression Write)
    {
        /// <summary>
        ///     Creates a new <see cref="AccessExpressions"/> instance with the same expression for reading and writing.
        /// </summary>
        /// <param name="ReadWrite">The expression used for both reading and writing.</param>
        public AccessExpressions(Expression ReadWrite)
            : this(ReadWrite, ReadWrite) { }

        /// <summary>
        ///     Variables to define in the provider block.
        /// </summary>
        public IEnumerable<ParameterExpression> Variables { get; init; } = [];

        /// <summary>
        ///     Expressions to execute before others the provider block, for initialization purposes.
        /// </summary>
        public IEnumerable<Expression> Init { get; init; } = [];
    }
}
