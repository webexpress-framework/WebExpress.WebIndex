using System.Linq.Expressions;
using WebExpress.WebIndex.Wql.History;

namespace WebExpress.WebIndex.Wql.Condition
{
    /// <summary>
    /// A condition on the former values of an attribute: <c>was</c>, <c>was not</c>,
    /// <c>was in</c>, <c>was not in</c> and <c>changed</c>. The history is asked when the
    /// statement is parsed, so the condition holds the answer of that moment, and a caller that
    /// keeps compiled statements must not keep one with such a condition.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public interface IWqlHistoryCondition<TIndexItem> : IWqlExpressionNodeFilterCondition<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the qualifiers of the condition and the ids the history answered.
        /// </summary>
        WqlHistoryClause<TIndexItem> History { get; }

        /// <summary>
        /// Builds the test of a former value, which compares like <c>=</c> and <c>in</c> do.
        /// </summary>
        /// <param name="param">An item parameter; the test does not read it.</param>
        /// <returns>The test over the value that stands for the attribute, or null where any
        /// change counts.</returns>
        internal Expression ToValueTest(ParameterExpression param);
    }
}
