using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using WebExpress.WebIndex.Wql.History;

namespace WebExpress.WebIndex.Wql.Condition
{
    /// <summary>
    /// The WQL condition <c>changed</c>: matches items whose attribute was changed after the item
    /// had been created (<c>State changed after "2026-01-01"</c>).
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public class WqlExpressionNodeFilterConditionChanged<TIndexItem> : WqlExpressionNodeFilterCondition<TIndexItem>, IWqlHistoryCondition<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the qualifiers of the condition and the ids the history answered.
        /// </summary>
        public WqlHistoryClause<TIndexItem> History { get; } = new();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlExpressionNodeFilterConditionChanged()
            : base("changed")
        {
        }

        /// <summary>
        /// Returns the items the history answered.
        /// </summary>
        /// <param name="indexDocument">The index document.</param>
        /// <returns>The ids of the matching items.</returns>
        public override IEnumerable<Guid> Apply(IIndexDocument<TIndexItem> indexDocument)
        {
            return History.Ids;
        }

        /// <summary>
        /// Builds the membership of an item in the ids the history answered.
        /// </summary>
        /// <param name="param">The parameter expression representing the index item.</param>
        /// <returns>The membership test.</returns>
        public override Expression ToExpression(ParameterExpression param)
        {
            return History.ToExpression(param);
        }

        /// <summary>
        /// Builds the test of a former value.
        /// </summary>
        /// <param name="param">An item parameter; the test does not read it.</param>
        /// <returns>Null, since any change counts.</returns>
        Expression IWqlHistoryCondition<TIndexItem>.ToValueTest(ParameterExpression param)
        {
            return null;
        }

        /// <summary>
        /// Converts the condition to a string, in a form the parser reads back.
        /// </summary>
        /// <returns>The condition with its qualifiers.</returns>
        public override string ToString()
        {
            return $"{(object)Function ?? Attribute} {Operator}{History}".Trim();
        }
    }
}
