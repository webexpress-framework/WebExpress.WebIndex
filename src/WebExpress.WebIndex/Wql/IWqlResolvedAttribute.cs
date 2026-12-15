using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// An attribute that resolves the conditions on its value itself. Its value lives where
    /// neither the store nor the item reaches, such as in rows of their own, so a condition
    /// that reads it would not translate into a query. The attribute is handed each condition
    /// as a test of its value and answers an expression over the item instead, typically the
    /// membership in the set of the items whose value passes the test, computed when the
    /// statement is built.
    /// </summary>
    /// <remarks>
    /// The resolution applies to a condition whose left-hand side is the attribute and whose
    /// right-hand side reads nothing of the item: <c>Priority = "High"</c>,
    /// <c>Estimate &gt; 3</c>, <c>Status in ("Open", "Done")</c>, <c>Due is null</c>. A
    /// condition that compares the attribute with another attribute or passes it through a
    /// function is built from <see cref="IWqlAttribute{TIndexItem}.ToExpression"/> as with any
    /// other attribute, as is an ordering by it.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public interface IWqlResolvedAttribute<TIndexItem> : IWqlAttribute<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Resolves a condition on the value of the attribute into a condition on the item.
        /// </summary>
        /// <param name="item">The parameter of the item.</param>
        /// <param name="condition">The condition as a test of the value: a lambda of one
        /// parameter of <see cref="IWqlAttribute{TIndexItem}.Type"/> that returns a
        /// <see cref="bool"/>. It is also called with null (the value of an item that holds
        /// none) and must then decide as the store would.</param>
        /// <returns>An expression over <paramref name="item"/> of type <see cref="bool"/>.</returns>
        Expression Resolve(ParameterExpression item, LambdaExpression condition);
    }
}
