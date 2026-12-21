using System;
using System.Collections.Generic;
using System.Linq;

namespace WebExpress.WebIndex.Wql.Function
{
    /// <summary>
    /// The base of a WQL function whose value is a set of values, such as the groups of the
    /// current user. Such a function stands where a list of values stands: after <c>in</c> and
    /// <c>not in</c>, alone (<c>Team in currentGroups()</c>) or among further values
    /// (<c>Team in ('Ops', currentGroups())</c>), where its values join the list. An item meets
    /// <c>in</c> when its attribute equals one of them, compared as a literal of the list would
    /// be; an empty set adds no value. Anywhere else, on either side of a comparison or as the
    /// argument of another function, the call is a parse error.
    /// </summary>
    /// <remarks>
    /// The values are computed by <see cref="EvaluateSet"/> when the query runs, like the value
    /// of every scalar function. A translatable query (<see cref="WqlQueryMode.Translatable"/>)
    /// computes them when the query is built, since a database receives them as a list.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public abstract class WqlExpressionNodeFilterFunctionSet<TIndexItem> : WqlExpressionNodeFilterFunctionScalar<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the type of the computed value: the list of the values of the set.
        /// </summary>
        public sealed override Type ReturnType => typeof(IReadOnlyList<object>);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The function name.</param>
        /// <param name="minArguments">The smallest number of arguments.</param>
        /// <param name="maxArguments">The largest number of arguments.</param>
        protected WqlExpressionNodeFilterFunctionSet(string name, int minArguments, int maxArguments)
            : base(name, minArguments, maxArguments)
        {
        }

        /// <summary>
        /// Computes the values of the set from the values of the arguments.
        /// </summary>
        /// <param name="arguments">The argument values in call order; a missing argument is absent from the list.</param>
        /// <returns>The values; null and a null value are left out.</returns>
        protected abstract IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments);

        /// <summary>
        /// Computes the value of the function: the list of the values of the set.
        /// </summary>
        /// <param name="arguments">The argument values in call order.</param>
        /// <returns>The values as a list, never null.</returns>
        protected sealed override object Evaluate(IReadOnlyList<object> arguments)
        {
            IReadOnlyList<object> values = [.. (EvaluateSet(arguments) ?? []).Where(x => x is not null)];

            return values;
        }
    }
}
