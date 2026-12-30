using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql.Condition
{
    /// <summary>
    /// A condition that a predicate function stands for, such as within("SD-12"). The condition
    /// was bound when the statement was parsed; it has no attribute and no operator.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public class WqlExpressionNodeFilterConditionPredicate<TIndexItem> : WqlExpressionNodeFilterCondition<TIndexItem>
        where TIndexItem : IIndexItem
    {
        private readonly Expression<Func<TIndexItem, bool>> _condition;
        private readonly IReadOnlyList<IWqlExpressionNode<TIndexItem>> _parameters;
        private readonly IReadOnlySet<Guid> _ids;
        private readonly Expression<Func<TIndexItem, bool>> _prominent;

        /// <summary>
        /// Gets the name the predicate was called by.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the argument values the predicate was bound with; empty where it was not bound.
        /// </summary>
        public IReadOnlyList<object> Arguments { get; }

        /// <summary>
        /// Gets whether the predicate searches a text (<see cref="Predicate.IWqlTextPredicate{TIndexItem}"/>),
        /// which a statement without an order of its own is ranked by.
        /// </summary>
        public bool IsText { get; internal init; }

        /// <summary>
        /// Gets whether the call was written in the short form, <c>~ "server"</c>, so the statement
        /// prints it as it was written.
        /// </summary>
        public bool IsShortForm { get; internal init; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The name the predicate was called by.</param>
        /// <param name="parameters">The arguments as written, so the statement prints the call and not its values.</param>
        /// <param name="arguments">The argument values the predicate was bound with.</param>
        /// <param name="condition">The bound condition.</param>
        /// <param name="ids">The ids the condition holds for, if the predicate names them; the index then answers without a scan.</param>
        /// <param name="prominent">The condition a hit at a prominent place meets, if the predicate tells the places apart.</param>
        internal WqlExpressionNodeFilterConditionPredicate(string name, IReadOnlyList<IWqlExpressionNode<TIndexItem>> parameters, IReadOnlyList<object> arguments, Expression<Func<TIndexItem, bool>> condition, IReadOnlySet<Guid> ids, Expression<Func<TIndexItem, bool>> prominent = null)
            : base(name, true)
        {
            Name = name;
            Arguments = arguments;
            _parameters = parameters;
            _condition = condition;
            _ids = ids;
            _prominent = prominent;
        }

        /// <summary>
        /// Returns the matching items. A predicate brings no reverse index of its own, so one
        /// that does not name its ids is evaluated against every item.
        /// </summary>
        /// <param name="indexDocument">The index document.</param>
        /// <returns>The ids of the matching items.</returns>
        public override IEnumerable<Guid> Apply(IIndexDocument<TIndexItem> indexDocument)
        {
            return _ids ?? Scan(indexDocument);
        }

        /// <summary>
        /// Returns the bound condition, applied to the item parameter of the statement.
        /// </summary>
        /// <param name="param">The item parameter.</param>
        /// <returns>The condition expression.</returns>
        public override Expression ToExpression(ParameterExpression param)
        {
            return new WqlParameterRebinder(_condition.Parameters[0], param).Visit(_condition.Body);
        }

        /// <summary>
        /// Returns the condition a hit at a prominent place meets, applied to the item parameter of
        /// the statement.
        /// </summary>
        /// <param name="param">The item parameter.</param>
        /// <returns>The condition expression, or null where the predicate does not tell the places apart.</returns>
        internal Expression ToProminentExpression(ParameterExpression param)
        {
            return _prominent is null
                ? null
                : new WqlParameterRebinder(_prominent.Parameters[0], param).Visit(_prominent.Body);
        }

        /// <summary>
        /// Returns the call as written, in the form the parser reads back.
        /// </summary>
        /// <returns>The call.</returns>
        public override string ToString()
        {
            if (IsShortForm)
            {
                return $"~ {_parameters[0]}";
            }

            return $"{Name}({string.Join(", ", _parameters.Select(x => x.ToString()))})";
        }
    }
}
