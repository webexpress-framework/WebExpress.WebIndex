using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql.Ranking;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Represents a WQL (WebExpress Query Language) statement with a specific index item type.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item. This type parameter must implement the IIndexItem interface.</typeparam>
    public class WqlStatement<TIndexItem> : IWqlStatement<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the original wql statement.
        /// </summary>
        public string Raw { get; internal set; }

        /// <summary>
        /// Returns the filter expression.
        /// </summary>
        public WqlExpressionNodeFilter<TIndexItem> Filter { get; internal set; }

        /// <summary>
        /// Returns the order expression.
        /// </summary>
        public WqlExpressionNodeOrder<TIndexItem> Order { get; internal set; }

        /// <summary>
        /// Returns the partitioning expression.
        /// </summary>
        public WqlExpressionNodePartitioning<TIndexItem> Partitioning { get; internal set; }

        /// <summary>
        /// Returns the ranking of the parser that read the statement, or null.
        /// </summary>
        internal IWqlRanking<TIndexItem> Ranking { get; set; }

        /// <summary>
        /// Returns true if the result is ordered by how well the items answer the statement: the
        /// order names the ranking, or the statement searches a text and names no order.
        /// </summary>
        public bool IsRanked => Order is not null
            ? Order.Attributes.Any(x => x.Ranking is not null)
            : Ranking is not null && WqlTextConditions.Of(Filter).Any();

        /// <summary>
        /// Returns true if there are any errors that occurred during parsing, false otherwise.
        /// </summary>
        public bool HasErrors => Error is not null;

        /// <summary>
        /// Returns the part in error of the original wql statement.
        /// </summary>
        public WqlExpressionError Error { get; internal set; }

        /// <summary>
        /// Returns the culture in which to run the wql.
        /// </summary>
        public CultureInfo Culture { get; internal set; }

        /// <summary>
        /// Returns the syntax tree of the wql query.
        /// </summary>
        public IWqlSyntaxTree<TIndexItem> AbstractSyntaxTree => new WqlSyntaxTree<TIndexItem>(Filter, Order, Partitioning);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="raw">The original wql statement.</param>
        internal WqlStatement(string raw)
        {
            Raw = raw;
        }

        /// <summary>
        /// Applies the filter to the index.
        /// </summary>
        /// <param name="indexDocument">The index document.</param>
        /// <returns>The data from the index.</returns>
        /// <exception cref="InvalidOperationException">The statement contains errors.</exception>
        public IQueryable<TIndexItem> Apply(IIndexDocument<TIndexItem> indexDocument)
        {
            ThrowIfErroneous();

            var filtered = Enumerable.Empty<TIndexItem>().AsQueryable();

            if (Filter is not null)
            {
                // an id set named by a predicate may hold ids no item carries any more
                filtered = Filter.Apply(indexDocument)
                    .Select(x => indexDocument.DocumentStore.GetItem(x))
                    .Where(x => x is not null)
                    .AsQueryable();
            }
            else
            {
                filtered = indexDocument?.DocumentStore.All.AsQueryable();
            }

            filtered = WqlOrderKeys.Apply(filtered, OrderKeys(WqlQueryMode.Exact));

            if (Partitioning is not null)
            {
                filtered = Partitioning.Apply(filtered);
            }

            return filtered;
        }

        /// <summary>
        /// Converts the current wql statemment to a query.
        /// </summary>
        /// <returns>
        /// An query that represents a query for retrieving indexed items.
        /// </returns>
        /// <exception cref="InvalidOperationException">The statement contains errors.</exception>
        public IQuery<TIndexItem> ToQuery()
        {
            return ToQuery(WqlQueryMode.Exact);
        }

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
        /// <exception cref="InvalidOperationException">The statement contains errors.</exception>
        public IQuery<TIndexItem> ToQuery(WqlQueryMode mode)
        {
            ThrowIfErroneous();

            var query = new Query<TIndexItem>() as IQuery<TIndexItem>;

            // filter
            if (Filter is not null)
            {
                // create the parameter: x => 
                var param = Expression.Parameter(typeof(TIndexItem), "x");

                // build the expression tree for the filter condition 
                var body = Filter.ToExpression(param);

                if (mode == WqlQueryMode.Translatable)
                {
                    body = WqlExpressionBuilder.ToTranslatable(body);
                }

                // wrap into a lambda: x => <body> 
                var lambda = Expression.Lambda<Func<TIndexItem, bool>>(body, param);

                // apply to the query 
                query = query.Where(lambda);
            }

            // order
            bool isFirst = true;
            foreach (var (keySelector, descending) in OrderKeys(mode))
            {
                if (isFirst)
                {
                    if (descending)
                    {
                        query = query.OrderByDesc(keySelector);
                    }
                    else
                    {
                        query = query.OrderByAsc(keySelector);
                    }
                    isFirst = false;
                }
                else
                {
                    if (descending)
                    {
                        query = query.ThenByDesc(keySelector);
                    }
                    else
                    {
                        query = query.ThenByAsc(keySelector);
                    }
                }
            }

            if (Partitioning is not null)
            {
                query = FoldPartitioning(query);
            }

            return query;
        }

        /// <summary>
        /// Returns the keys the result is sorted by. The keys that order items of the same rank
        /// follow those of the statement, so they never overrule one it names.
        /// </summary>
        /// <param name="mode">The kind of query provider the keys are built for.</param>
        /// <returns>The keys, the most significant one first; none for an unordered statement.</returns>
        private IReadOnlyList<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> OrderKeys(WqlQueryMode mode)
        {
            var attributes = Order?.Attributes ?? [];

            if (!IsRanked)
            {
                return [.. attributes.SelectMany(x => x.Keys())];
            }

            return
            [
                .. Order is null
                    ? Rewrite(Ranking.Rank(Filter))
                    : attributes.SelectMany(x => x.Ranking is null ? x.Keys() : Rewrite(x.Keys())),
                .. (attributes.FirstOrDefault(x => x.Ranking is not null)?.Ranking ?? Ranking).TieBreakers
            ];

            // a ranking repeats the conditions of the filter, which the provider has to translate
            IEnumerable<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> Rewrite(IEnumerable<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> keys)
            {
                return mode != WqlQueryMode.Translatable
                    ? keys
                    : keys.Select(x => (Expression.Lambda<Func<TIndexItem, object>>(WqlExpressionBuilder.ToTranslatable(x.KeySelector.Body), x.KeySelector.Parameters), x.Descending));
            }
        }

        /// <summary>
        /// Transfers the skip and take functions to the query as one offset and an optional
        /// limit. The functions are folded in the order they are written, through the same
        /// <see cref="WqlExpressionNodePartitioning{TIndexItem}.Window"/> that the reverse
        /// index path applies, so both execution paths cut out the same items.
        /// </summary>
        /// <param name="query">The query to page.</param>
        /// <returns>The query with offset and limit applied.</returns>
        private IQuery<TIndexItem> FoldPartitioning(IQuery<TIndexItem> query)
        {
            var (skip, take) = Partitioning.Window;

            if (skip > 0)
            {
                query = query.WithSkip(skip);
            }

            if (take.HasValue)
            {
                query = query.WithTake(take.Value);
            }

            return query;
        }

        /// <summary>
        /// Rejects the execution of a statement that contains errors. Such a statement is
        /// incomplete, and running what was understood of it would answer another question
        /// than the one asked.
        /// </summary>
        /// <exception cref="InvalidOperationException">The statement contains errors.</exception>
        private void ThrowIfErroneous()
        {
            if (HasErrors)
            {
                throw new InvalidOperationException($"The WQL statement '{Raw}' contains errors and cannot be executed: {Error.Message}");
            }
        }

        /// <summary>
        /// Converts the WQL expression to a string.
        /// </summary>
        /// <returns>The WQL expression as a string.</returns>
        public override string ToString()
        {
            if (Error is not null)
            {
                return Raw;
            }

            return string.Format
            (
                "{0} {1} {2} {3}",
                Filter is not null ? Filter.ToString() : "",
                Order is not null ? Order.ToString() : "",
                Partitioning is not null ? Partitioning.ToString() : "",
                Error is not null ? Error.ToString() : ""
            ).Trim();
        }
    }
}