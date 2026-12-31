using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text;
using WebExpress.WebIndex.Wql.Predicate;

namespace WebExpress.WebIndex.Wql.History
{
    /// <summary>
    /// The part a condition on former values has beyond an ordinary one: the qualifiers behind
    /// it (<c>after</c>, <c>before</c>, <c>during</c>, <c>by</c>) and the ids of the items the
    /// history answered when the statement was parsed.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public sealed class WqlHistoryClause<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the point in time given with <c>after</c>, or null.
        /// </summary>
        public WqlExpressionNodeParameter<TIndexItem> After { get; internal set; }

        /// <summary>
        /// Gets the point in time given with <c>before</c>, or null.
        /// </summary>
        public WqlExpressionNodeParameter<TIndexItem> Before { get; internal set; }

        /// <summary>
        /// Gets the first bound given with <c>during</c>, or null.
        /// </summary>
        public WqlExpressionNodeParameter<TIndexItem> From { get; internal set; }

        /// <summary>
        /// Gets the second bound given with <c>during</c>, or null.
        /// </summary>
        public WqlExpressionNodeParameter<TIndexItem> To { get; internal set; }

        /// <summary>
        /// Gets the author given with <c>by</c>, or null.
        /// </summary>
        public WqlExpressionNodeParameter<TIndexItem> By { get; internal set; }

        /// <summary>
        /// Gets or sets the ids of the items the history answered; empty until the condition is
        /// bound.
        /// </summary>
        internal HashSet<Guid> Ids { get; set; } = [];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        internal WqlHistoryClause()
        {
        }

        /// <summary>
        /// Returns the parameters of the qualifiers that are given.
        /// </summary>
        /// <returns>The parameters.</returns>
        internal IEnumerable<WqlExpressionNodeParameter<TIndexItem>> Parameters()
        {
            foreach (var parameter in new[] { After, Before, From, To, By })
            {
                if (parameter is not null)
                {
                    yield return parameter;
                }
            }
        }

        /// <summary>
        /// Builds the membership of an item in the ids.
        /// </summary>
        /// <param name="param">The item parameter.</param>
        /// <returns>The membership test.</returns>
        internal Expression ToExpression(ParameterExpression param)
        {
            var contains = IWqlIdPredicate<TIndexItem>.Contains(Ids);

            return new WqlParameterRebinder(contains.Parameters[0], param).Visit(contains.Body);
        }

        /// <summary>
        /// Returns the qualifiers as written, in a form the parser reads back.
        /// </summary>
        /// <returns>The qualifiers, each led by a blank; empty without any.</returns>
        public override string ToString()
        {
            var text = new StringBuilder();

            if (After is not null)
            {
                text.Append($" after {After}");
            }

            if (Before is not null)
            {
                text.Append($" before {Before}");
            }

            if (From is not null)
            {
                text.Append($" during ({From}, {To})");
            }

            if (By is not null)
            {
                text.Append($" by {By}");
            }

            return text.ToString();
        }
    }
}
