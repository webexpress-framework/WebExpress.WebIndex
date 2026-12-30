using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Describes the order attribute of a WQL statement.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public class WqlExpressionNodeOrderAttribute<TIndexItem> : IWqlExpressionNode<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the tokens associated with this syntax tree node.
        /// </summary>
        public IEnumerable<IWqlToken> Tokens { get; internal set; }

        /// <summary>
        /// Returns the attribute expressions.
        /// </summary>
        public WqlExpressionNodeAttribute<TIndexItem> Attribute { get; internal set; }

        /// <summary>
        /// Returns the descending expressions.
        /// </summary>
        public bool Descending { get; internal set; }

        /// <summary>
        /// Returns the ranking the order names instead of an attribute, as in
        /// <c>order by relevance</c>, or null.
        /// </summary>
        public Ranking.IWqlRanking<TIndexItem> Ranking { get; internal set; }

        /// <summary>
        /// Returns true if the order was written with <c>asc</c>. An attribute ascends anyway; a
        /// ranking puts the best items first unless it is asked for the reverse.
        /// </summary>
        public bool Ascending { get; internal set; }

        /// <summary>
        /// Returns the filter of the statement, which a ranking judges the items by.
        /// </summary>
        internal WqlExpressionNodeFilter<TIndexItem> Filter { get; set; }

        /// <summary>
        /// Returns the position of the attbibute within the order by statement.
        /// </summary>
        public int Position { get; internal set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        internal WqlExpressionNodeOrderAttribute()
        {
        }

        /// <summary>
        /// Applies the filter to the unfiltered data object.
        /// Supports dot-separated nested property paths.
        /// </summary>
        /// <param name="unfiltered">The unfiltered data.</param>
        /// <returns>The filtered data.</returns>
        public IQueryable<TIndexItem> Apply(IQueryable<TIndexItem> unfiltered)
        {
            ArgumentNullException.ThrowIfNull(unfiltered);
            ArgumentNullException.ThrowIfNull(Attribute);

            return WqlOrderKeys.Apply(unfiltered, Keys(), Position > 0);
        }

        /// <summary>
        /// Returns the keys this part of the order sorts by: one for an attribute, those of the
        /// ranking for a ranking.
        /// </summary>
        /// <returns>The keys, the most significant one first.</returns>
        internal IEnumerable<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> Keys()
        {
            if (Ranking is not null)
            {
                return Ranking.Rank(Filter).Select(x => (x.KeySelector, x.Descending != Ascending));
            }

            var parameter = Expression.Parameter(typeof(TIndexItem), "x");

            return [(Expression.Lambda<Func<TIndexItem, object>>(ToExpression(parameter), parameter), Descending)];
        }

        /// <summary>
        /// Builds a LINQ expression representing the property used for ordering in 
        /// this order-by attribute.
        /// </summary>
        /// <param name="param">
        /// The parameter expression representing the index item in the generated
        /// expression tree (e.g., <c>x</c> in <c>x => x.Property</c>).
        /// </param>
        /// <returns>
        /// An expression representing the property to order by.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <c>Attribute</c> is <c>null</c>.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown for a ranking, which orders by several keys and by no property.
        /// </exception>
        public Expression ToExpression(ParameterExpression parameter)
        {
            ArgumentNullException.ThrowIfNull(Attribute);

            if (Ranking is not null)
            {
                throw new InvalidOperationException($"'{Attribute}' ranks the items and is no property to order by.");
            }

            // build the property access expression: x => x.Property 
            var body = Attribute.ToExpression(parameter);

            // convert to object to satisfy order requirements 
            return Expression.Convert(body, typeof(object));
        }

        /// <summary>
        /// Converts the order expression to a string.
        /// </summary>
        /// <returns>The order expression as a string.</returns>
        public override string ToString()
        {
            return string.Format("{0} {1}", Attribute.ToString(), Descending || Ranking is not null && !Ascending ? "desc" : "asc").Trim();
        }
    }
}
