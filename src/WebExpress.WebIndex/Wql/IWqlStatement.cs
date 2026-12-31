using System.Globalization;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Represents a WQL (WebExpress Query Language) statement with a specific index item type.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public interface IWqlStatement<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the original wql statement.
        /// </summary>
        string Raw { get; }

        /// <summary>
        /// Returns true if there are any errors that occurred during parsing, false otherwise.
        /// </summary>
        bool HasErrors { get; }

        /// <summary>
        /// Returns the part in error of the original wql statement.
        /// </summary>
        WqlExpressionError Error { get; }

        /// <summary>
        /// Returns the culture in which to run the wql.
        /// </summary>
        CultureInfo Culture { get; }

        /// <summary>
        /// Returns the filter expression.
        /// </summary>
        WqlExpressionNodeFilter<TIndexItem> Filter { get; }

        /// <summary>
        /// Returns the order expression.
        /// </summary>
        WqlExpressionNodeOrder<TIndexItem> Order { get; }

        /// <summary>
        /// Returns the partitioning expression.
        /// </summary>
        WqlExpressionNodePartitioning<TIndexItem> Partitioning { get; }

        /// <summary>
        /// Returns true if the result is ordered by how well the items answer the statement
        /// (<see cref="Ranking.IWqlRanking{TIndexItem}"/>): the order names the ranking, or the
        /// statement searches a text and names no order.
        /// </summary>
        bool IsRanked { get; }

        /// <summary>
        /// Returns the syntax tree of the wql query.
        /// </summary>
        IWqlSyntaxTree<TIndexItem> AbstractSyntaxTree { get; }

        /// <summary>
        /// Applies the filter to the index.
        /// </summary>
        /// <param name="indexDocument">The index document.</param>
        /// <returns>The data ids from the index.</returns>
        IQueryable<TIndexItem> Apply(IIndexDocument<TIndexItem> indexDocument);

        /// <summary>
        /// Converts the current wql statemment to a query.
        /// </summary>
        /// <returns>
        /// An query that represents a query for retrieving indexed items.
        /// </returns>
        IQuery<TIndexItem> ToQuery();

        /// <summary>
        /// Converts the current wql statement to a query for a specific kind of query provider.
        /// </summary>
        /// <param name="mode">
        /// <see cref="WqlQueryMode.Translatable"/> for providers such as a database that cannot
        /// run the text matcher of the index.
        /// </param>
        /// <returns>
        /// An query that represents a query for retrieving indexed items.
        /// </returns>
        IQuery<TIndexItem> ToQuery(WqlQueryMode mode);
    }
}
