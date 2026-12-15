using System;
using System.Linq.Expressions;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// An attribute a statement may name besides the properties of the item: a value the
    /// application computes for an item, such as a field it stores apart from the item. It
    /// stands wherever a property may stand, in a condition, as the value of a comparison and
    /// in an ordering, and every operator applies to it by its type.
    /// </summary>
    /// <remarks>
    /// An attribute is registered with a parser (<see cref="WqlParser{TIndexItem}.RegisterAttribute"/>),
    /// so it may differ per parse, for example by the items the caller may read. A property of
    /// the item takes precedence over an attribute of the same name.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public interface IWqlAttribute<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the name a statement writes, a single word of letters, digits and
        /// underscores that starts with a letter or an underscore.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Returns the type of the value, which decides the operators and the literals the
        /// attribute is compared with.
        /// </summary>
        Type Type { get; }

        /// <summary>
        /// Builds the expression that reads the value of an item.
        /// </summary>
        /// <param name="item">The parameter of the item.</param>
        /// <returns>An expression of <see cref="Type"/>.</returns>
        Expression ToExpression(ParameterExpression item);
    }
}
