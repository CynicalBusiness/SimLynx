using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping.Contexts;

/// <summary>
///     A config slot for defining context, allowing for prototyping objects which will be stored in the build context
///     for use by other configs.
/// </summary>
/// <remarks>
///     To define a context type, subclass this slot and close <typeparamref name="TContext"/> to the type of the facet,
///     leaving <typeparamref name="TSubject"/> as a open generic to be closed by the prototype.
///     <br/>
///     That is: <c>MyContextConfigSlot&lt;TSubject&gt; : ContextConfigSlot&lt;TSubject, MyFacet&gt;</c> where
///     <c>MyFacet</c> is the type of the facet.
///     <br/>
///     Context slots will prototype their instance before the the main prototype and store it in the build context,
///     keyed by <typeparamref name="TContext"/>, for use by other configs.
/// </remarks>
/// <typeparam name="TSubject">The subject of the prototype to which the facet is attached</typeparam>
/// <typeparam name="TContext">The type of the facet</typeparam>
public abstract class ContextConfigSlot<TSubject, TContext>
    : PrototypeConfigSlotBase<TSubject, IFacetPropertyConfig<TSubject, TContext>>
    where TSubject : class, IPrototypeSubject
    where TContext : class, IBlueprintContext
{
    /// <summary>
    /// Gets the context key for a <typeparamref name="TContext"/> facet config slot with the given <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The identifier of the facet config slot</param>
    /// <returns>The context key for the facet config slot</returns>
    public static TypeKey<TContext> GetContextKey(Identifier id) => new(id);

    /// <summary>
    /// Creates a new facet config slot.
    /// </summary>
    /// <param name="prototype">The prototype to which the facet is attached</param>
    /// <param name="context">The context to use for the inner facet prototype.</param>
    public ContextConfigSlot(IPrototype<TSubject> prototype, IPrototypeContext context)
        : base(prototype)
    {
        var baseFacetPrototype = prototype.Base?[Id] is ContextConfigSlot<TSubject, TContext> baseSlot
            ? baseSlot.FacetPrototype
            : null;
        FacetPrototype = new(Id, context) { Base = baseFacetPrototype };
    }

    /// <summary>
    /// The prototype used to configure the facet's instance.
    /// </summary>
    public FacetPrototype<TContext> FacetPrototype { get; }

    /// <summary>
    /// The type key used to store the facet instance in the build context.
    /// </summary>
    /// <remarks>
    /// Uses <see cref="GetContextKey(Identifier)"/> with the current <see cref="IPrototypeConfigMap.Id"/> by default
    /// to create the key.
    /// </remarks>
    public virtual TypeKey<TContext> ContextKey => GetContextKey(Id);

    /// <inheritdoc/>
    public override void Configure(IBlueprintBuilder<TSubject> builder)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));

        var facetBlueprint = FacetPrototype.Compile();
        builder.ConfigureBeforeCreate(
            (ctx) =>
            {
                var facet = facetBlueprint.CreateInstance(ctx.Scope);
                ctx.Context.Set(ContextKey, facet);
            }
        );
    }

    /// <inheritdoc/>
    protected override IFacetPropertyConfig<TSubject, TContext>? Create(Identifier id)
    {
        var propConfig = FacetPrototype.Properties.Get(id);
        if (propConfig is null)
        {
            return null;
        }

        return new FacetPropertyConfig<TSubject, TContext>(propConfig);
    }
}
