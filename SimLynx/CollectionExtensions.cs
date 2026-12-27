using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using SimLynx.Core;

namespace SimLynx;

/// <summary>
/// Provides extension methods for collections.
/// </summary>
public static class CollectionExtensions
{
    /// <summary>
    /// Delegate for <see cref="TrySelect{TItem, TResult}"/>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <typeparam name="TResult"></typeparam>
    /// <param name="item"></param>
    /// <param name="result"></param>
    /// <returns></returns>
    public delegate bool TrySelectDelegate<TItem, TResult>(TItem item, [MaybeNullWhen(false)] out TResult result);

    #region IEnumerable<T>
    /// <typeparam name="T">The type of elements in the source sequence.</typeparam>
    /// <param name="this">The source sequence.</param>
    extension<T>(IEnumerable<T> @this)
    {
        /// <summary>
        /// Performs the specified action on each element of the source sequence and yields the element.
        /// </summary>
        /// <param name="action">The action to perform on each element.</param>
        /// <returns>An <see cref="IEnumerable{T}"/> that yields the elements of the source sequence after performing the action on each element.</returns>
        public IEnumerable<T> Tap(Action<T> action)
        {
            foreach (var item in @this)
            {
                action(item);
                yield return item;
            }
        }

        /// <summary>
        /// Enumerates the source sequence and performs the specified action on each element.
        /// </summary>
        /// <param name="action">The action to perform</param>
        public void ForEach(Action<T, int> action)
        {
            int index = 0;
            foreach (var item in @this)
            {
                action(item, index++);
            }
        }

        /// <inheritdoc cref="ForEach{T}(IEnumerable{T}, Action{T, int})"/>
        public void ForEach(Action<T> action)
        {
            @this.ForEach((item, _) => action(item));
        }

        /// <summary>
        /// Attempts to select a value from each element in the source sequence using the specified selector function.
        /// If the selector function returns <c>false</c> for an element, that element is skipped.
        /// </summary>
        /// <typeparam name="TResult">The type of the result value.</typeparam>
        /// <param name="selector">The selector function</param>
        /// <returns>An enumeration of successful selections</returns>
        public IEnumerable<TResult> TrySelect<TResult>(TrySelectDelegate<T, TResult> selector)
        {
            foreach (var item in @this)
            {
                if (selector(item, out var result))
                {
                    yield return result;
                }
            }
        }

        /// <summary>
        /// Tries to get the first element of the source sequence, returning <c>true</c> if successful and
        /// <c>false</c> if the sequence is empty.
        /// </summary>
        /// <param name="result">The first element of the sequence if successful; otherwise, the default value of <typeparamref name="T"/>.</param>
        /// <returns><c>true</c> if the first element was successfully retrieved; otherwise, <c>false</c>.</returns>
        public bool TryGetFirst([MaybeNullWhen(false)] out T result)
        {
            var enumerator = @this.GetEnumerator();
            if (enumerator.MoveNext())
            {
                result = enumerator.Current;
                return true;
            }

            result = default;
            return false;
        }

        /// <summary>
        /// Tries to get the first element of the source sequence that satisfies the specified predicate, returning
        /// <c>true</c> if successful and <c>false</c> if no such element exists.
        /// </summary>
        /// <param name="predicate">The predicate function to test each element.</param>
        /// <param name="result">The first element that satisfies the predicate if successful; otherwise, the default value of <typeparamref name="T"/>.</param>
        /// <returns><c>true</c> if an element satisfying the predicate was successfully retrieved; otherwise, <c>false</c>.</returns>
        public bool TryGetFirst(Func<T, bool> predicate, [MaybeNullWhen(false)] out T result)
        {
            return @this.Where(predicate).TryGetFirst(out result);
        }

        /// <summary>
        /// Creates a new <see cref="ReplayEnumerable{T}"/> that can be enumerated multiple times, yielding the same
        /// sequence of items each time but only ever enumerating the source once.
        /// </summary>
        /// <remarks>
        /// This is useful for expensive enumerations best performed both lazily and only once.
        /// </remarks>
        /// <returns></returns>
        public ReplayEnumerable<T> Replay()
        {
            return new ReplayEnumerable<T>(@this);
        }
    }
    #endregion

    #region IEnumerable<IEnumerable<T>>
    extension<T>(IEnumerable<IEnumerable<T>> @this)
    {
        /// <summary>
        /// Computes the Cartesian product of the sequences in the source sequence, returning an enumeration of all
        /// possible combinations of elements from each sequence.
        /// </summary>
        /// <remarks>
        /// The resulting sequences will have a length equal to the number of source sequences.
        /// <br/>
        /// Enumeration is lazy, but source sequences are enumerated multiple times based on the number of items
        /// in each sequence after it.
        /// </remarks>
        /// <returns>An enumeration of all possible combinations of elements from each sequence.</returns>
        public IEnumerable<IEnumerable<T>> CartesianProduct()
        {
            // see: https://ericlippert.com/2010/06/28/computing-a-cartesian-product-with-linq/
            IEnumerable<IEnumerable<T>> results =
            [
                [],
            ];
            return @this.Aggregate(
                results,
                (acc, seq) =>
                {
                    return acc.SelectMany(accItem => seq.Select(seqItem => accItem.Append(seqItem)));
                }
            );
        }
    }
    #endregion

    #region IReadOnlyDictionary<Type, TLimit>
    extension<TLimit>(IReadOnlyDictionary<Type, TLimit> @this)
    {
        /// <summary>
        ///     Attempts to retrieve the <typeparamref name="T"/> value from the dictionary.
        /// </summary>
        /// <typeparam name="T">The type of the value to retrieve.</typeparam>
        /// <param name="value">Contains the value associated with the specified type if it exists; otherwise, the default value for the type.</param>
        /// <returns>
        ///     <see langword="true"/> only if a <typeparamref name="T"/> value exists.
        /// </returns>
        public bool TryGetValue<T>([MaybeNullWhen(false)] out T value)
            where T : TLimit
        {
            if (@this.TryGetValue(typeof(T), out var obj) && obj is T typedValue)
            {
                value = typedValue;
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        ///     Determines whether the dictionary contains a value of type <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The type of the value to check for.</typeparam>
        /// <returns>
        ///     <see langword="true"/> only if a <typeparamref name="T"/> value exists.
        /// </returns>
        public bool ContainsKey<T>()
            where T : TLimit
        {
            return @this.ContainsKey(typeof(T));
        }
    }
    #endregion
}
