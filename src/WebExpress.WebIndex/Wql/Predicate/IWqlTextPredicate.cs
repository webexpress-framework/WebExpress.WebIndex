using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql.Predicate
{
    /// <summary>
    /// A predicate that searches an item for a text, such as fulltext("server"). Besides the
    /// condition it tells which hits stand at a prominent place, a title say, so a ranking can put
    /// them first without searching again.
    /// </summary>
    /// <remarks>
    /// A statement that calls a text predicate counts as one that searches with <c>~</c>: it is
    /// ordered by the ranking of the parser unless it names an order of its own.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public interface IWqlTextPredicate<TIndexItem> : IWqlPredicate<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Binds the arguments of a call to its hits.
        /// </summary>
        /// <param name="arguments">The values of the call's arguments, as <see cref="IWqlPredicate{TIndexItem}.Bind"/> receives them.</param>
        /// <returns>The hits.</returns>
        /// <exception cref="ArgumentException">The arguments do not name anything the predicate knows.</exception>
        WqlTextHits<TIndexItem> BindText(IReadOnlyList<object> arguments);

        /// <summary>
        /// Binds the arguments to the condition alone.
        /// </summary>
        /// <param name="arguments">The values of the call's arguments.</param>
        /// <returns>The condition.</returns>
        Expression<Func<TIndexItem, bool>> IWqlPredicate<TIndexItem>.Bind(IReadOnlyList<object> arguments)
        {
            return BindText(arguments)?.Condition;
        }
    }
}
