using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Wql.Condition;

namespace WebExpress.WebIndex.Wql.Ranking
{
    /// <summary>
    /// Finds the conditions of a filter that search a text: the word search <c>~</c> on an
    /// attribute and the calls of a <see cref="Predicate.IWqlTextPredicate{TIndexItem}"/>.
    /// </summary>
    internal static class WqlTextConditions
    {
        /// <summary>
        /// Returns the text conditions of a filter. A condition within the argument of a predicate
        /// speaks of other items and is left out.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
        /// <param name="filter">The filter, or null.</param>
        /// <param name="negated">Whether the filter stands under a negation.</param>
        /// <returns>The conditions, and whether each is negated.</returns>
        public static IEnumerable<(WqlExpressionNodeFilterCondition<TIndexItem> Condition, bool Negated)> Of<TIndexItem>(WqlExpressionNodeFilter<TIndexItem> filter, bool negated = false)
            where TIndexItem : IIndexItem
        {
            return filter switch
            {
                null => [],
                WqlExpressionNodeFilterBinary<TIndexItem> binary => Of(binary.LeftFilter, negated).Concat(Of(binary.RightFilter, negated)),
                WqlExpressionNodeFilterNot<TIndexItem> not => Of(not.NegatedFilter, !negated),
                _ => IsText(filter.Condition) ? [(filter.Condition, negated)] : []
            };
        }

        /// <summary>
        /// Returns the text a condition searches for, by which conditions on different places are
        /// told to search for the same.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
        /// <param name="condition">The text condition.</param>
        /// <returns>The text in lower case.</returns>
        public static string TextOf<TIndexItem>(WqlExpressionNodeFilterCondition<TIndexItem> condition)
            where TIndexItem : IIndexItem
        {
            var text = condition switch
            {
                WqlExpressionNodeFilterConditionPredicate<TIndexItem> predicate => string.Join(' ', predicate.Arguments),
                WqlExpressionNodeFilterConditionBinary<TIndexItem> { Parameter: { IsConstant: true } parameter } => WqlValueConverter.ToText(parameter.GetValue()),
                _ => condition.ToString()
            };

            return (text ?? "").Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Returns whether a condition searches a text. The negated word search is derived from the
        /// word search but finds what does not hold it.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
        /// <param name="condition">The condition.</param>
        /// <returns>True for a text condition.</returns>
        private static bool IsText<TIndexItem>(WqlExpressionNodeFilterCondition<TIndexItem> condition)
            where TIndexItem : IIndexItem
        {
            return condition is WqlExpressionNodeFilterConditionPredicate<TIndexItem> { IsText: true }
                || condition is WqlExpressionNodeFilterConditionBinaryLike<TIndexItem> and not WqlExpressionNodeFilterConditionBinaryNotLike<TIndexItem>;
        }
    }
}
