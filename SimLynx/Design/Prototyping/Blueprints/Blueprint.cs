using System;
using System.Collections.Generic;
using System.Linq;
using Autofac;
using SimLynx.Core;
using SimLynx.Core.Collections;
using SimLynx.Core.Hooks;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     An immutable compiled blueprint for a prototype, containing all information necessary to create, configure, or
///     otherwise build a(n) <typeparamref name="TSubject"/> instance.
/// </summary>
/// <typeparam name="TSubject">The type of the subject.</typeparam>
/// <remarks>
///     All state from the compile options is snapshotted on construction; the options object itself is not retained.
/// </remarks>
/// <param name="options">Options for compiling the blueprint.</param>
public class Blueprint<TSubject>(IBlueprintCompileOptions<TSubject> options) : IBlueprint<TSubject>
{
    private readonly BlueprintConfigAction[] preCreateHandlers = [.. options.PreCreateHandlers];
    private readonly BlueprintSubjectAction<TSubject>[] postCreateHandlers = [.. options.PostCreateHandlers];
    private readonly BlueprintSubjectFactory<TSubject> subjectFactory = options.SubjectFactory;
    private readonly TypedDictionary<IBlueprintContext?>.Readonly context = new TypedDictionary<IBlueprintContext?>(
        options.Context
    ).AsReadOnly();

    /// <summary>
    ///     The compiled (compile-time) context of this blueprint, which is merged into each instance's context before
    ///     any handlers run.
    /// </summary>
    public IReadOnlyTypedDictionary<IBlueprintContext?> Context => context;

    /// <inheritdoc/>
    public IPrototype Prototype { get; } = options.Prototype;

    /// <inheritdoc/>
    public TSubject CreateInstance(IBlueprintCreateOptions<TSubject> instanceOptions)
    {
        var config = new InstanceConfig(Prototype, instanceOptions.Container);
        config.Context.Merge(context);
        config.Context.Merge(instanceOptions.Context);
        config.AddParameters(CovariantTypedParameter.From(Prototype, typeof(IPrototype)));

        foreach (var handler in preCreateHandlers.Concat(instanceOptions.PreCreateHandlers))
        {
            handler.Invoke(config);
        }

        if (instanceOptions.Container.TryResolve(out IHook<OnPrototypeInstanceCreating>? onBeforeCreateHook))
        {
            onBeforeCreateHook.InvokeSync(new(this, config));
        }

        var instance = subjectFactory.Invoke(config);

        foreach (var handler in postCreateHandlers.Concat(instanceOptions.PostCreateHandlers))
        {
            handler.Invoke(config, instance);
        }

        if (instanceOptions.Container.TryResolve(out IHook<OnPrototypeInstanceCreated>? onCreateHook))
        {
            onCreateHook.InvokeSync(new(this, instance));
        }

        return instance;
    }

    /// <summary>
    ///     Configuration context used during instance creation.
    /// </summary>
    /// <param name="prototype">The prototype associated with this configuration.</param>
    /// <param name="container">The container used to resolve dependencies for the subject being created.</param>
    public class InstanceConfig(IPrototype prototype, IComponentContext container) : IBlueprintInstanceConfig
    {
        /// <inheritdoc/>
        public IComponentContext Container { get; init; } = container;

        /// <inheritdoc/>
        public ITypedDictionary<IBlueprintContext?> Context { get; init; } = new TypedDictionary<IBlueprintContext?>();

        /// <inheritdoc/>
        public IPrototype Prototype { get; } = prototype;

        /// <inheritdoc/>
        public Type SubjectType => typeof(TSubject);
    }

    /// <summary>
    ///     Builder used by configs to construct a blueprint for a given subject type.
    /// </summary>
    /// <param name="prototype">The prototype associated with the blueprint.</param>
    /// <param name="container">The container of the compilation; see <see cref="IBlueprintBuilder.Container"/>.</param>
    /// <param name="subjectFactory">The factory used to create the subject for each instance.</param>
    public class Draft(
        IPrototype prototype,
        IComponentContext container,
        BlueprintSubjectFactory<TSubject> subjectFactory
    ) : IBlueprintDraft<TSubject>, ICloneable<Draft>
    {
        /// <summary>
        ///     Creates a new <see cref="Draft"/> for the given <paramref name="prototype"/> that resolves its subject
        ///     type from the blueprint's resolution container.
        /// </summary>
        /// <typeparam name="T">The type the subject is registered to the container as.</typeparam>
        /// <param name="prototype">The prototype associated with the blueprint.</param>
        /// <param name="container">The container of the compilation.</param>
        /// <returns>A new <see cref="Draft"/> instance.</returns>
        public static Draft FromContainer<T>(IPrototype<TSubject> prototype, IComponentContext container)
            where T : notnull, TSubject
        {
            return new Draft(
                prototype,
                container,
                (config) =>
                {
                    var parameters = config.Parameters.Reverse(); // Autofac uses first-match, we want last-match to override
                    return config.Container.Resolve<T>(parameters);
                }
            );
        }

        /// <inheritdoc/>
        public ITypedDictionary<IBlueprintContext?> Context { get; init; } = new TypedDictionary<IBlueprintContext?>();

        /// <inheritdoc/>
        public IPrototype Prototype { get; } = prototype;

        /// <inheritdoc/>
        public IComponentContext Container { get; } = container;

        /// <inheritdoc/>
        public Type SubjectType => typeof(TSubject);

        /// <summary>
        ///     Action invoked on each creation attempt but before the subject is created.
        /// </summary>
        public List<BlueprintConfigAction> PreCreateHandlers { get; init; } = [];

        /// <summary>
        ///     The list of actions to be invoked after a new instance of the subject is created.
        /// </summary>
        public List<BlueprintSubjectAction<TSubject>> PostCreateHandlers { get; init; } = [];

        /// <inheritdoc/>
        public BlueprintSubjectFactory<TSubject> SubjectFactory { get; } = subjectFactory;

        /// <inheritdoc/>
        public Blueprint<TSubject> Build()
        {
            // build every context draft before replacing any, so drafts may still reach each other while building
            var drafts = Context.Where(entry => entry.Value is IBlueprintContextDraft).ToList();
            var built = drafts.Select(entry => (entry.Key, Value: ((IBlueprintContextDraft)entry.Value!).Build(this)));
            foreach (var (key, value) in built.ToList())
            {
                IDictionary<Type, IBlueprintContext?> entries = Context;
                entries.Remove(key);
                if (value is not null)
                {
                    entries[value.GetType()] = value;
                }
            }

            return new Blueprint<TSubject>(this);
        }

        IBlueprint<TSubject> IBlueprintBuilder<TSubject>.Build() => Build();

        /// <inheritdoc/>
        public IBlueprintOptions Options
        {
            init => Merge(value);
        }

        /// <inheritdoc/>
        public bool Merge(IBlueprintOptions options)
        {
            Context.Merge(options.Context);

            if (options is IBlueprintInstanceOptions<TSubject> instanceOptions)
            {
                PreCreateHandlers.AddRange(instanceOptions.PreCreateHandlers);
                PostCreateHandlers.AddRange(instanceOptions.PostCreateHandlers);
            }

            return true;
        }

        /// <inheritdoc/>
        public Draft Clone()
        {
            return new(Prototype, Container, SubjectFactory) { Options = this };
        }

        object ICloneable.Clone() => Clone();

        IBlueprintInstanceOptions<TSubject> ICloneable<IBlueprintInstanceOptions<TSubject>>.Clone() => Clone();
    }
}
