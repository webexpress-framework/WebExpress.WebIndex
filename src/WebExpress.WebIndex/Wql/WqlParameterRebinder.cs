using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Puts the item parameter of a statement in place of the parameter of a condition that was
    /// built on its own.
    /// </summary>
    /// <param name="from">The parameter of the condition.</param>
    /// <param name="to">The item parameter of the statement.</param>
    internal sealed class WqlParameterRebinder(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        /// <summary>
        /// Replaces the parameter.
        /// </summary>
        /// <param name="node">The parameter.</param>
        /// <returns>The replacement.</returns>
        protected override Expression VisitParameter(ParameterExpression node)
        {
            return node == from ? to : base.VisitParameter(node);
        }
    }
}
