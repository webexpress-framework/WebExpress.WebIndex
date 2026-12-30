using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebIndex.Wql.Condition;

namespace WebExpress.WebIndex.Wql.Ranking
{
    /// <summary>
    /// Ranks items by where the texts a statement searches for stand in them: a hit at a prominent
    /// place, a title say, outranks any number of hits elsewhere.
    /// </summary>
    /// <remarks>
    /// Every searched text counts once per item, at its best place. An item is ranked by the number
    /// of texts it holds at a prominent place, then by the number of those it holds elsewhere. The
    /// keys are built from the conditions of the statement itself, so an item is ranked by exactly
    /// the hits that selected it: a condition that finds parts of words in a database counts parts of
    /// words, and what a condition does not find for the reader cannot move an item. A negated
    /// condition is no hit.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public sealed class WqlTextRanking<TIndexItem> : IWqlRanking<TIndexItem>
        where TIndexItem : IIndexItem
    {
        private readonly HashSet<string> _prominent;

        /// <summary>
        /// Gets the word an order names the ranking by.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the keys that order items of the same rank.
        /// </summary>
        public IReadOnlyList<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> TieBreakers { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The word an order names the ranking by.</param>
        /// <param name="prominent">The names of the attributes whose hits count more, a path written with dots.</param>
        /// <param name="tieBreakers">The keys that order items of the same rank.</param>
        public WqlTextRanking(string name, IEnumerable<string> prominent, params (Expression<Func<TIndexItem, object>> KeySelector, bool Descending)[] tieBreakers)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            Name = name;
            TieBreakers = tieBreakers ?? [];
            _prominent = new HashSet<string>(prominent ?? [], StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the keys that put the best items of a filter first.
        /// </summary>
        /// <param name="filter">The filter of the statement, or null if it has none.</param>
        /// <returns>The keys; none where the filter searches no text.</returns>
        public IReadOnlyList<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> Rank(WqlExpressionNodeFilter<TIndexItem> filter)
        {
            var param = Expression.Parameter(typeof(TIndexItem), "x");
            var prominent = new List<Expression>();
            var other = new List<Expression>();

            foreach (var text in WqlTextConditions.Of(filter).Where(x => !x.Negated).Select(x => x.Condition).GroupBy(WqlTextConditions.TextOf))
            {
                var best = AnyOf(text.Select(x => Prominent(x, param)));
                var rest = AnyOf(text.Where(x => !IsProminent(x)).Select(x => x.ToResolvedExpression(param)));

                if (best is not null)
                {
                    prominent.Add(best);
                }

                if (rest is not null)
                {
                    other.Add(best is null ? rest : Expression.AndAlso(Expression.Not(best), rest));
                }
            }

            return [.. new[] { prominent, other }
                .Where(x => x.Count > 0)
                .Select(x => (Expression.Lambda<Func<TIndexItem, object>>(Expression.Convert(CountOf(x), typeof(object)), param), true))];
        }

        /// <summary>
        /// Returns whether every hit of a condition stands at a prominent place.
        /// </summary>
        /// <param name="condition">The condition.</param>
        /// <returns>True for a condition on one of the prominent attributes.</returns>
        private bool IsProminent(WqlExpressionNodeFilterCondition<TIndexItem> condition)
        {
            return condition.Function is null && condition.Attribute is { } attribute && _prominent.Contains(attribute.Name);
        }

        /// <summary>
        /// Builds the test whether a condition has a hit at a prominent place.
        /// </summary>
        /// <param name="condition">The condition.</param>
        /// <param name="param">The item parameter.</param>
        /// <returns>The test, or null for a condition that has none.</returns>
        private Expression Prominent(WqlExpressionNodeFilterCondition<TIndexItem> condition, ParameterExpression param)
        {
            return condition is WqlExpressionNodeFilterConditionPredicate<TIndexItem> predicate
                ? predicate.ToProminentExpression(param)
                : IsProminent(condition) ? condition.ToResolvedExpression(param) : null;
        }

        /// <summary>
        /// Joins tests into one that holds where one of them does.
        /// </summary>
        /// <param name="tests">The tests; null entries are left out.</param>
        /// <returns>The test, or null without any.</returns>
        private static Expression AnyOf(IEnumerable<Expression> tests)
        {
            return tests.Where(x => x is not null).Aggregate((Expression)null, (left, right) => left is null ? right : Expression.OrElse(left, right));
        }

        /// <summary>
        /// Counts the tests that hold.
        /// </summary>
        /// <param name="tests">The tests, at least one.</param>
        /// <returns>The number, as a sum a query provider translates.</returns>
        private static Expression CountOf(IEnumerable<Expression> tests)
        {
            return tests
                .Select(x => (Expression)Expression.Condition(x, Expression.Constant(1), Expression.Constant(0)))
                .Aggregate(Expression.Add);
        }
    }
}
