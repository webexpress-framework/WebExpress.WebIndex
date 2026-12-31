using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql.Predicate
{
    /// <summary>
    /// What a text predicate found. Both conditions run in memory and in a query provider, so they
    /// keep to what a provider can translate, such as the Contains of a list of ids.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    /// <param name="Condition">The condition an item that contains the text meets.</param>
    /// <param name="Prominent">The condition an item meets that contains it at a prominent place, or null where the places do not differ.</param>
    public sealed record WqlTextHits<TIndexItem>(Expression<Func<TIndexItem, bool>> Condition, Expression<Func<TIndexItem, bool>> Prominent)
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the hits of a search that names them by their ids.
        /// </summary>
        /// <param name="ids">The ids of all items that contain the text.</param>
        /// <param name="prominent">The ids of those that contain it at a prominent place.</param>
        /// <returns>The hits.</returns>
        public static WqlTextHits<TIndexItem> Of(IEnumerable<Guid> ids, IEnumerable<Guid> prominent)
        {
            return new WqlTextHits<TIndexItem>(IWqlIdPredicate<TIndexItem>.Contains(ids.ToHashSet()), IWqlIdPredicate<TIndexItem>.Contains(prominent.ToHashSet()));
        }
    }
}
