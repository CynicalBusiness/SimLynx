using System.Collections.Generic;
using System.Collections.Immutable;
using Autofac;
using Autofac.Core;

namespace SimLynx.Design.Prototyping.Blueprints;

/// <summary>
///     Extensions related to blueprints.
/// </summary>
public static class BlueprintExtensions
{
    extension(IBlueprintOptions @this)
    {
        /// <summary>
        ///     Gets the list of Autofac injection parameters to be used when creating the subject. Parameters may be
        ///     added to this list by pre-create handlers to provide additional injection parameters for the subject.
        /// </summary>
        public ImmutableList<Parameter> Parameters =>
            @this.Context.TryGetValue<InjectionConfig>(out var ic) ? ic.Parameters : [];
    }

    extension(IBlueprintInstanceConfig @this)
    {
        /// <summary>
        ///     Gets the list of Autofac injection parameters to be used when creating the subject. Parameters may be
        ///     added to this list by pre-create handlers to provide additional injection parameters for the subject.
        /// </summary>
        public ImmutableList<Parameter> Parameters
        {
            get => @this.Context.TryGetValue<InjectionConfig>(out var ic) ? ic.Parameters : [];
            set
            {
                @this.Context.Set(
                    (@this.Context.TryGetValue<InjectionConfig>(out var ic) ? ic : InjectionConfig.Default) with
                    {
                        Parameters = value,
                    }
                );
            }
        }

        /// <summary>
        ///     Adds the given <paramref name="parameters"/> to the list of Autofac injection parameters to be used when
        ///     creating the subject.
        /// </summary>
        /// <param name="parameters">The Autofac injection parameters to add.</param>
        public void AddParameters(params Parameter[] parameters)
        {
            @this.Parameters = @this.Parameters.AddRange(parameters);
        }

        /// <summary>
        ///     Adds the given <paramref name="parameters"/> to the list of Autofac injection parameters to be used when
        ///     creating the subject.
        /// </summary>
        /// <param name="parameters">The Autofac injection parameters to add.</param>
        public void AddParameters(IEnumerable<Parameter> parameters)
        {
            @this.Parameters = @this.Parameters.AddRange(parameters);
        }
    }

    extension<TSubject>(IBlueprint<TSubject> @this)
    {
        /// <summary>
        ///     Creates a new instance of the subject type in the specified <paramref name="container"/> using the
        ///     default options for the blueprint.
        /// </summary>
        /// <returns>The new instance.</returns>
        public TSubject CreateInstance(IComponentContext container)
        {
            return @this.CreateInstance(new BlueprintCreateRequest<TSubject>(container));
        }
    }
}
