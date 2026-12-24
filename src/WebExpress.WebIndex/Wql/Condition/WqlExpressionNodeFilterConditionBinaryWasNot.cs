using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using WebExpress.WebIndex.Wql.History;

namespace WebExpress.WebIndex.Wql.Condition
{
    /// <summary>
    /// The WQL condition <c>was not</c>: matches items whose attribute never held the value, the
    /// complement of <see cref="WqlExpressionNodeFilterConditionBinaryWas{TIndexItem}"/>.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public class WqlExpressionNodeFilterConditionBinaryWasNot<TIndexItem> : WqlExpressionNodeFilterConditionBinaryComparison<TIndexItem>, IWqlHistoryCondition<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the qualifiers of the condition and the ids the history answered.
        /// </summary>
        public WqlHistoryClause<TIndexItem> History { get; } = new();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlExpressionNodeFilterConditionBinaryWasNot()
            : base("was not", WqlComparisonOperator.Equal)
        {
        }

        /// <summary>
        /// Returns the items the history answered, turned around.
        /// </summary>
        /// <param name="indexDocument">The index document.</param>
        /// <returns>The ids of the matching items.</returns>
        public override IEnumerable<Guid> Apply(IIndexDocument<TIndexItem> indexDocument)
        {
            return Complement(indexDocument, History.Ids);
        }

        /// <summary>
        /// Builds the membership of an item in the ids the history answered, negated.
        /// </summary>
        /// <param name="param">The parameter expression representing the index item.</param>
        /// <returns>The membership test.</returns>
        public override Expression ToExpression(ParameterExpression param)
        {
            return Expression.Not(History.ToExpression(param));
        }

        /// <summary>
        /// Builds the test of a former value.
        /// </summary>
        /// <param name="param">An item parameter; the test does not read it.</param>
        /// <returns>The test over the value that stands for the attribute.</returns>
        Expression IWqlHistoryCondition<TIndexItem>.ToValueTest(ParameterExpression param)
        {
            return base.ToExpression(param);
        }

        /// <summary>
        /// Converts the condition to a string, in a form the parser reads back.
        /// </summary>
        /// <returns>The condition with its qualifiers.</returns>
        public override string ToString()
        {
            return base.ToString() + History;
        }
    }
}
