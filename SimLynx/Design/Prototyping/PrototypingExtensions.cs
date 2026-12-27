using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Autofac;
using Autofac.Core.Registration;
using SimLynx.Design.Prototyping.Blueprints;

namespace SimLynx.Design.Prototyping;

/// <summary>
/// Extension methods for prototyping-related interfaces and classes.
/// </summary>
public static class PrototypingExtensions
{
    extension(IPrototypeConfig @this)
    {
        /// <summary>
        /// The prototype that this config is associated with.
        /// </summary>
        /// <remarks>
        /// If this config is itself a prototype, this property will return this prototype.
        /// </remarks>
        public IPrototype? Prototype
        {
            get
            {
                if (@this is IPrototype prototype)
                {
                    return prototype;
                }

                // a prototype is the slot of its root config
                if (@this.Slot is IPrototype slotPrototype)
                {
                    return slotPrototype;
                }

                return @this.Slot?.Parent?.Prototype;
            }
        }

        /// <summary>
        /// The parent config of this config, or <see langword="null"/> if this config is the root of its graph.
        /// </summary>
        public IPrototypeConfig? Parent => @this.Slot?.Parent;

        /// <summary>
        /// The <see cref="get_Prototype"/> of the <see cref="get_Parent"/> of this config, or <see langword="null"/> if
        /// this config is the root of its graph.
        /// </summary>
        public IPrototype? ParentPrototype => @this.Parent?.Prototype;
    }

    extension<TValue>(IValuePrototypeConfig<TValue> @this)
    {
        /// <summary>
        /// Tries to create a factory function to create a value from this configuration, applying all configurations
        /// to the value.
        /// </summary>
        /// <param name="provider">The created provider function if successful.</param>
        /// <returns><c>true</c> if a provider function was successfully created; otherwise, <c>false</c>.</returns>
        public bool TryCreateProvider([MaybeNullWhen(false)] out IValuePrototypeConfig<TValue>.Provider provider)
        {
            if (!@this.TryCreateFactory(out var factory))
            {
                provider = null;
                return false;
            }

            var configFunc = @this.CombineConfigurations();
            provider = context => configFunc(factory(context));
            return true;
        }
    }

    extension(IPrototypeConfigMap @this)
    {
        /// <summary>
        ///     Gets the config of the given type for the given <paramref name="id"/>, if it exists and is assignable
        ///     to <typeparamref name="TConfig"/>.
        /// </summary>
        /// <typeparam name="TConfig">The type of the configuration to retrieve.</typeparam>
        /// <param name="id">The name of the configuration slot.</param>
        /// <returns>
        ///     The configuration of the given type if it exists and is assignable to <typeparamref name="TConfig"/>;
        ///     otherwise, <see langword="null"/>.
        /// </returns>
        public TConfig? GetConfig<TConfig>(Identifier id)
            where TConfig : class, IPrototypeConfig
        {
            // note: slots are only covariant in their config type, so check the config rather than the slot type
            return @this[id]?.Config as TConfig;
        }

        /// <inheritdoc cref="GetConfig{TConfig}(IPrototypeConfigMap, Identifier)"/>
        public TConfig? GetConfig<TConfig>(TypeId<TConfig> id)
            where TConfig : class, IPrototypeConfig
        {
            return @this.GetConfig<TConfig>(id.Id);
        }
    }

    extension<TSlot>(IPrototypeConfigMap<TSlot> @this)
        where TSlot : class, IPrototypeConfigSlot
    {
        /// <summary>
        /// Gets the slots in this map that have a config.
        /// </summary>
        public IEnumerable<TSlot> ConfiguredSlots => @this.CurrentSlots.Where(slot => slot.HasConfig);

        /// <summary>
        /// Gets a slot from this map by a given <paramref name="slotKey"/>, if it exists and is of the correct type.
        /// </summary>
        /// <typeparam name="T">The type of the slot to retrieve.</typeparam>
        /// <param name="slotKey">The key of the slot to retrieve.</param>
        /// <returns>The slot if it exists and is of the correct type; otherwise, <c>null</c>.</returns>
        public T? GetSlot<T>(TypeId<T> slotKey)
            where T : class, IPrototypeConfigSlot
        {
            return @this[slotKey.Id] as T;
        }
    }

    extension<TSubject>(IPrototype<TSubject> @this)
    {
        /// <summary>
        ///     Compiles this prototype using the given <paramref name="container"/> and no initial context.
        /// </summary>
        /// <param name="container">The container of the compilation.</param>
        /// <returns>A compiled blueprint for this prototype.</returns>
        public IBlueprint<TSubject> Compile(IComponentContext container)
        {
            return @this.Compile(new BlueprintCompileRequest(container));
        }
    }

    extension(IPrototype @this)
    {
        /// <summary>
        /// Determines if this prototype is, or its prototype chain contains, the given prototype.
        /// </summary>
        /// <param name="prototype">The prototype to check against.</param>
        /// <returns>True if this prototype is, or its prototype chain contains, the given prototype; otherwise, false.</returns>
        public bool Extends(IPrototype prototype)
        {
            var current = @this;
            while (current is not null)
            {
                if (current == prototype)
                {
                    return true;
                }
                current = current.Base;
            }
            return false;
        }
    }

    extension(ContainerBuilder @this)
    {
        /// <summary>
        /// Registers a prototype configuration slot type with the given <paramref name="def"/> in the container.
        /// </summary>
        /// <param name="def">The prototype config slot definition to register.</param>
        /// <returns>The module registrar for the registered module.</returns>
        public IModuleRegistrar RegisterPrototypeConfigSlot(PrototypeConfigSlotCatalog.Definition def)
        {
            return @this.RegisterModule(new PrototypeConfigModule(def));
        }
    }
}
