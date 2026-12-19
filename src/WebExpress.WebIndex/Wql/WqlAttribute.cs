using System;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// An attribute whose value is read by a selector over the item, such as
    /// <c>x =&gt; Fields.Number(x, "Estimate")</c>.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    public class WqlAttribute<TIndexItem, TValue> : IWqlAttribute<TIndexItem>
        where TIndexItem : IIndexItem
    {
        private readonly Expression<Func<TIndexItem, TValue>> _selector;

        /// <summary>
        /// Returns the name a statement writes.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Returns the type of the value.
        /// </summary>
        public Type Type => typeof(TValue);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The name a statement writes.</param>
        /// <param name="selector">The selector that reads the value of an item.</param>
        public WqlAttribute(string name, Expression<Func<TIndexItem, TValue>> selector)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(selector);

            Name = name;
            _selector = selector;
        }

        /// <summary>
        /// Builds the expression that reads the value of an item: the body of the selector,
        /// on the given parameter.
        /// </summary>
        /// <param name="item">The parameter of the item.</param>
        /// <returns>An expression of <see cref="Type"/>.</returns>
        public Expression ToExpression(ParameterExpression item)
        {
            return new Rebind(_selector.Parameters[0], item).Visit(_selector.Body);
        }

        /// <summary>
        /// Replaces the parameter of the selector with the parameter of the statement.
        /// </summary>
        private sealed class Rebind : ExpressionVisitor
        {
            private readonly ParameterExpression _from;
            private readonly ParameterExpression _to;

            /// <summary>
            /// Initializes a new instance of the class.
            /// </summary>
            /// <param name="from">The parameter of the selector.</param>
            /// <param name="to">The parameter of the statement.</param>
            public Rebind(ParameterExpression from, ParameterExpression to)
            {
                _from = from;
                _to = to;
            }

            /// <summary>
            /// Replaces the parameter of the selector.
            /// </summary>
            /// <param name="node">The parameter.</param>
            /// <returns>The parameter of the statement, or the node itself.</returns>
            protected override Expression VisitParameter(ParameterExpression node)
            {
                return node == _from ? _to : base.VisitParameter(node);
            }
        }
    }
}
