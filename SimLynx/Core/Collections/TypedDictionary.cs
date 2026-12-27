using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace SimLynx.Core.Collections;

/// <summary>
///     A type of dictionary which allows for storing and retrieving values by a type.
/// </summary>
/// <remarks>
///     Stored values are ensured to be assignable to the type under which they are stored, and all are bounded by
///     an upper limit type of <typeparamref name="TLimit"/>.
///     <br/>
///     Useful for storing values in a context where the <em>types</em> of values may be known at compile time, but
///     which specific ones are present may not be.
///     <br/>
///     When using the generic-typed methods in this dictionary, the generic type parameter may be specified manually,
///     or be inferred from a provided type key.
/// </remarks>
/// <typeparam name="TLimit">The upper bound limit type for all dictionary values.</typeparam>
/// <param name="capacity">The initial capacity of the dictionary.</param>
public class TypedDictionary<TLimit>(int capacity) : ITypedDictionary<TLimit>
{
    /// <summary>
    ///     A <see cref="TypeKey{T}"/> representing the limit type of this dictionary.
    /// </summary>
    public static readonly TypeKey<TLimit> LimitKey = TypeKey.Of<TLimit>();

    private static readonly MethodInfo _mergeMethod = typeof(TypedDictionary<TLimit>).GetMethod(
        nameof(TryApplyMerge),
        BindingFlags.NonPublic | BindingFlags.Instance
    )!;

    internal readonly Dictionary<Type, TLimit> _dictionary = new(capacity);

    /// <summary>
    /// Creates a new <see cref="TypedDictionary{T}"/> with the default comparer.
    /// </summary>
    public TypedDictionary()
        : this(capacity: 0) { }

    /// <summary>
    /// Creates a new <see cref="TypedDictionary{T}"/> containing a copy of the entries of <paramref name="source"/>.
    /// </summary>
    /// <remarks>
    /// This is a shallow copy: the values themselves are not cloned. Unlike <see cref="Merge"/>, entries are copied
    /// as-is, without merging into any existing values.
    /// </remarks>
    /// <param name="source">The dictionary to copy entries from.</param>
    public TypedDictionary(IReadOnlyTypedDictionary<TLimit> source)
        : this(capacity: source?.Count ?? throw new ArgumentNullException(nameof(source)))
    {
        foreach (var (key, value) in source)
        {
            this[key] = value;
        }
    }

    /// <inheritdoc/>
    public TLimit this[Type key]
    {
        get => _dictionary[key];
        set
        {
            if (!key.IsAssignableTo(typeof(TLimit)))
            {
                throw new ArgumentException(
                    $"The type '{key}' is not assignable to the limit type '{typeof(TLimit)}'.",
                    nameof(key)
                );
            }

            if (value is null)
            {
                _dictionary[key] = default!;
                return;
            }

            if (!key.IsInstanceOfType(value))
            {
                throw new ArgumentException($"The value is not assignable to the type '{key}'.", nameof(value));
            }

            _dictionary[key] = value;
        }
    }

    /// <inheritdoc/>
    public ICollection<Type> Keys => _dictionary.Keys;

    IEnumerable<Type> IReadOnlyDictionary<Type, TLimit>.Keys => Keys;

    /// <inheritdoc/>
    public ICollection<TLimit> Values => _dictionary.Values;

    IEnumerable<TLimit> IReadOnlyDictionary<Type, TLimit>.Values => Values;

    /// <inheritdoc/>
    public bool IsReadOnly => false;

    /// <inheritdoc/>
    public int Count => _dictionary.Count;

    /// <inheritdoc/>
    public bool ContainsKey(Type key)
    {
        return _dictionary.ContainsKey(key);
    }

    /// <inheritdoc/>
    public bool Contains(KeyValuePair<Type, TLimit> item)
    {
        return _dictionary.TryGetValue(item.Key, out var value)
            && EqualityComparer<TLimit>.Default.Equals(value, item.Value);
    }

    /// <inheritdoc/>
    public bool ContainsKey<T>(TypeKey<T> key = default)
        where T : TLimit
    {
        return ContainsKey(typeof(T));
    }

    /// <inheritdoc/>
    public void Add(Type key, TLimit value)
    {
        if (ContainsKey(key))
        {
            throw new ArgumentException($"An element with the key '{key}' already exists.", nameof(key));
        }

        this[key] = value;
    }

    /// <inheritdoc/>
    public void Add(KeyValuePair<Type, TLimit> item)
    {
        Add(item.Key, item.Value);
    }

    /// <inheritdoc/>
    public void Add<T>(T value, TypeKey<T> key = default)
        where T : TLimit
    {
        Add(key.Type, value);
    }

    /// <summary>
    ///     Sets the value for the specified <paramref name="type"/>, replacing any existing value.
    /// </summary>
    /// <param name="type">The type of the key to set.</param>
    /// <param name="value">The value to set for the specified type.</param>
    public void Set(Type type, TLimit value)
    {
        this[type] = value;
    }

    /// <inheritdoc/>
    public void Set<T>(T value, TypeKey<T> key = default)
        where T : TLimit
    {
        Set(key.Type, value);
    }

    /// <inheritdoc/>
    public bool Remove(Type key)
    {
        return _dictionary.Remove(key);
    }

    /// <inheritdoc/>
    public bool Remove<T>(TypeKey<T> key = default)
        where T : TLimit
    {
        return Remove(key.Type);
    }

    /// <inheritdoc/>
    bool ICollection<KeyValuePair<Type, TLimit>>.Remove(KeyValuePair<Type, TLimit> item)
    {
        if (Contains(item))
        {
            return Remove(item.Key);
        }

        return false;
    }

    /// <inheritdoc/>
    public void Clear()
    {
        _dictionary.Clear();
    }

    /// <inheritdoc/>
#pragma warning disable CS8767 // Nullability of reference types in type of parameter doesn't match implicitly implemented member (possibly because of nullability attributes). - The dictionary interface is not null-aware in netstandard.
    public bool TryGetValue(Type key, [MaybeNullWhen(false)] out TLimit value)
#pragma warning restore CS8767
    {
        return _dictionary.TryGetValue(key, out value);
    }

    /// <inheritdoc/>
    public bool TryGetValue<T>([MaybeNullWhen(false)] out T value, TypeKey<T> key = default)
        where T : TLimit
    {
        if (TryGetValue(key.Type, out var rawValue) && rawValue is T typedValue)
        {
            value = typedValue;
            return true;
        }

        value = default!;
        return false;
    }

    /// <inheritdoc/>
    public bool Merge(IReadOnlyTypedDictionary<TLimit> other)
    {
        bool wasAnyMerged = false;

        foreach (var kvp in other)
        {
            try
            {
                if (TryGetValue(kvp.Key, out var current))
                {
                    if (kvp.Value is null)
                    {
                        continue;
                    }

                    var mergeFunc = _mergeMethod.MakeGenericMethod(kvp.Value.GetType());
                    var wasMerged = (bool)mergeFunc.Invoke(this, [current, kvp.Value])!;
                    if (wasMerged)
                    {
                        continue;
                    }
                }

                this[kvp.Key] = kvp.Value;
                wasAnyMerged = true;
            }
            catch
            {
                continue;
            }
        }

        return wasAnyMerged;
    }

    private bool TryApplyMerge<T>(object current, T incoming)
        where T : TLimit
    {
        if (current is IMergeable<T> mergeable)
        {
            return mergeable.Merge(incoming);
        }
        return false;
    }

    /// <summary>
    ///     Creates a readonly wrapper around this <see cref="TypedDictionary{TLimit}"/>.
    /// </summary>
    /// <remarks>
    ///     Note that the readonly wrapper does not create a copy of the underlying dictionary, so changes to the
    ///     original dictionary will be reflected in the readonly wrapper.
    /// </remarks>
    /// <returns>A readonly wrapper around this dictionary.</returns>
    public Readonly AsReadOnly()
    {
        return new Readonly(this);
    }

    void ICollection<KeyValuePair<Type, TLimit>>.CopyTo(KeyValuePair<Type, TLimit>[] array, int arrayIndex)
    {
        ((ICollection<KeyValuePair<Type, TLimit>>)_dictionary).CopyTo(array, arrayIndex);
    }

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<Type, TLimit>> GetEnumerator()
    {
        return _dictionary.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// Readonly wrapper around a <see cref="TypedDictionary{TLimit}"/>.
    /// </summary>
    /// <param name="source">The source dictionary.</param>
    public class Readonly(TypedDictionary<TLimit> source) : IReadOnlyTypedDictionary<TLimit>
    {
        /// <summary>
        ///     An empty readonly context dictionary.
        /// </summary>
        public static readonly Readonly Empty = new([]);

        /// <inheritdoc/>
        public TLimit this[Type key] => source[key];

        /// <inheritdoc/>
        public IEnumerable<Type> Keys => source.Keys;

        /// <inheritdoc/>
        public IEnumerable<TLimit> Values => source.Values;

        /// <inheritdoc/>
        public int Count => source.Count;

        /// <inheritdoc/>
        public bool ContainsKey(Type key)
        {
            return source.ContainsKey(key);
        }

        /// <inheritdoc cref="TypedDictionary{TLimit}.ContainsKey{T}(TypeKey{T})"/>
        public bool ContainsKey<T>(TypeKey<T> key = default)
            where T : TLimit
        {
            return ContainsKey(key.Type);
        }

        /// <inheritdoc/>
#pragma warning disable CS8767 // Nullability of reference types in type of parameter doesn't match implicitly implemented member (possibly because of nullability attributes). - The dictionary interface is not null-aware in netstandard.
        public bool TryGetValue(Type key, [MaybeNullWhen(false)] out TLimit value)
#pragma warning restore CS8767
        {
            return source.TryGetValue(key, out value);
        }

        /// <inheritdoc/>
        public bool TryGetValue<T>([MaybeNullWhen(false)] out T value, TypeKey<T> key = default)
            where T : TLimit
        {
            if (source.TryGetValue(key.Type, out var rawValue) && rawValue is T typedValue)
            {
                value = typedValue;
                return true;
            }

            value = default!;
            return false;
        }

        /// <inheritdoc/>
        public IEnumerator<KeyValuePair<Type, TLimit>> GetEnumerator()
        {
            return source.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
