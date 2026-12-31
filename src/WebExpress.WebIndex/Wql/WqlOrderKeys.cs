using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Sorts items by a list of keys, the most significant one first.
    /// </summary>
    internal static class WqlOrderKeys
    {
        /// <summary>
        /// Applies the keys to a sequence.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the items.</typeparam>
        /// <param name="items">The items.</param>
        /// <param name="keys">The keys; without any the items keep their order.</param>
        /// <param name="follow">Whether the keys refine the order the items already have.</param>
        /// <returns>The sorted items.</returns>
        public static IQueryable<TIndexItem> Apply<TIndexItem>(IQueryable<TIndexItem> items, IEnumerable<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> keys, bool follow = false)
        {
            var ordered = follow ? items as IOrderedQueryable<TIndexItem> : null;

            foreach (var (selector, descending) in keys)
            {
                ordered = (ordered, descending) switch
                {
                    (null, false) => items.OrderBy(selector),
                    (null, true) => items.OrderByDescending(selector),
                    (_, false) => ordered.ThenBy(selector),
                    _ => ordered.ThenByDescending(selector)
                };
            }

            return ordered ?? items;
        }
    }
}
