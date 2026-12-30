using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql.Ranking
{
    /// <summary>
    /// Orders the items a statement finds by how well they answer it. No property holds that value,
    /// as it depends on what the statement searches for, so the application registers a ranking;
    /// without one a statement is ordered by attributes only.
    /// </summary>
    /// <remarks>
    /// <c>order by relevance</c> asks for the ranking by its name, best items first;
    /// <c>asc</c> turns it around. A statement that searches a text with <c>~</c> or a
    /// <see cref="Predicate.IWqlTextPredicate{TIndexItem}"/> and names no order is ranked as well.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public interface IWqlRanking<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the word an order names the ranking by, such as relevance. A property of the item
        /// of the same name takes precedence, a registered attribute does not.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Gets the keys that order items of the same rank, applied behind every other key of a
        /// ranked statement. They should end with one that differs for every item, or the pages of
        /// a result may repeat or miss one.
        /// </summary>
        IReadOnlyList<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> TieBreakers { get; }

        /// <summary>
        /// Returns the keys that put the best items of a filter first.
        /// </summary>
        /// <param name="filter">The filter of the statement, or null if it has none.</param>
        /// <returns>The keys, the most significant one first; none where the filter searches no text.</returns>
        IReadOnlyList<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> Rank(WqlExpressionNodeFilter<TIndexItem> filter);
    }
}
