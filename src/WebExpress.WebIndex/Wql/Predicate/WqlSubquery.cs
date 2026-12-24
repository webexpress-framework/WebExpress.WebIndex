using System;
using System.Linq.Expressions;
using WebExpress.WebIndex.Queries;

namespace WebExpress.WebIndex.Wql.Predicate
{
    /// <summary>
    /// A condition written as the argument of a predicate, such as the one in
    /// linkedWith(State = "open"). The predicate decides which items it asks, and with whose
    /// permissions; the condition itself runs nothing.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public sealed class WqlSubquery<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the parsed condition.
        /// </summary>
        public WqlExpressionNodeFilter<TIndexItem> Filter { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="filter">The parsed condition.</param>
        internal WqlSubquery(WqlExpressionNodeFilter<TIndexItem> filter)
        {
            Filter = filter;
        }

        /// <summary>
        /// Returns the condition as a lambda.
        /// </summary>
        /// <param name="mode">The kind of query provider the condition is built for.</param>
        /// <returns>The condition.</returns>
        public Expression<Func<TIndexItem, bool>> ToExpression(WqlQueryMode mode = WqlQueryMode.Exact)
        {
            var param = Expression.Parameter(typeof(TIndexItem), "x");
            var body = Filter.ToExpression(param);

            if (mode == WqlQueryMode.Translatable)
            {
                body = WqlExpressionBuilder.ToTranslatable(body);
            }

            return Expression.Lambda<Func<TIndexItem, bool>>(body, param);
        }

        /// <summary>
        /// Returns the condition as a query.
        /// </summary>
        /// <param name="mode">The kind of query provider the query is built for.</param>
        /// <returns>The query.</returns>
        public IQuery<TIndexItem> ToQuery(WqlQueryMode mode = WqlQueryMode.Exact)
        {
            return new Query<TIndexItem>().Where(ToExpression(mode));
        }

        /// <summary>
        /// Returns the condition as written, in a form the parser reads back.
        /// </summary>
        /// <returns>The condition.</returns>
        public override string ToString()
        {
            return Filter.ToString();
        }
    }
}
