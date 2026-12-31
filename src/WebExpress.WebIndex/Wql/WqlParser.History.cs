using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebIndex.Wql.Condition;
using WebExpress.WebIndex.Wql.Function;
using WebExpress.WebIndex.Wql.History;
using WebExpress.WebIndex.Wql.Predicate;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// The part of the parser that reads the conditions on former values and asks the history.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public partial class WqlParser<TIndexItem>
    {
        /// <summary>
        /// Gets or sets what answers the conditions on former values (<c>was</c>,
        /// <c>was not</c>, <c>was in</c>, <c>was not in</c>, <c>changed</c>). Without a provider
        /// a statement with such a condition is refused.
        /// </summary>
        public IWqlHistoryProvider<TIndexItem> HistoryProvider { get; set; }

        /// <summary>
        /// Parses a condition and, where it asks for former values, the qualifiers behind it, and
        /// binds it to the answer of the history.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="followers">The token types that may follow the completed condition.</param>
        /// <param name="bind">Whether the history is asked; an analysis reads the syntax only.</param>
        /// <returns>The condition node.</returns>
        private WqlExpressionNodeFilterCondition<TIndexItem> ParseHistoryCondition(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionType[] followers, bool bind)
        {
            var errorCount = errors.Count;
            var condition = ParseCondition(tokenQueue, ilaQueue, errors, followers);

            if (condition is IWqlHistoryCondition<TIndexItem> history)
            {
                ParseHistoryQualifiers(history.History, tokenQueue, ilaQueue, errors, followers);

                // a condition in error is not executed, so the history is not asked
                if (bind && errors.Count == errorCount)
                {
                    BindHistory(condition, history, errors);
                }
            }

            return condition;
        }

        /// <summary>
        /// Parses the qualifiers of a condition on former values, in any order, each at most once.
        /// </summary>
        /// <param name="clause">The clause that receives them.</param>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="followers">The token types that may follow the completed condition.</param>
        private void ParseHistoryQualifiers(WqlHistoryClause<TIndexItem> clause, Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionType[] followers)
        {
            WqlExpressionType[] next = [.. followers, WqlExpressionType.HistoryQualifier];

            while (true)
            {
                var token = PeekToken(tokenQueue);
                var word = token?.Value?.ToLowerInvariant();

                if (word is not ("after" or "before" or "during" or "by"))
                {
                    foreach (var parameter in clause.Parameters())
                    {
                        ValidateParameter(parameter, parameter == clause.By ? typeof(string) : typeof(DateTime), errors);
                    }

                    return;
                }

                var repeated = word switch
                {
                    "after" => clause.After is not null || clause.From is not null,
                    "before" => clause.Before is not null || clause.From is not null,
                    "during" => clause.From is not null || clause.After is not null || clause.Before is not null,
                    _ => clause.By is not null
                };

                if (repeated)
                {
                    throw new WqlParseException("webexpress.webindex:wql.history_duplicate", token);
                }

                ReadToken(tokenQueue);

                ilaQueue.Enqueue(new WqlLookaheadToken(token, WqlExpressionType.HistoryQualifier)
                {
                    ExpectedNextTokens = word == "during" ? [WqlExpressionType.OpenParenthesis] : [WqlExpressionType.Parameter, WqlExpressionType.Function]
                });

                switch (word)
                {
                    case "after":
                        clause.After = ParseParameter(tokenQueue, ilaQueue, true, next);
                        break;
                    case "before":
                        clause.Before = ParseParameter(tokenQueue, ilaQueue, true, next);
                        break;
                    case "by":
                        clause.By = ParseParameter(tokenQueue, ilaQueue, true, next);
                        break;
                    default:
                        if (!PeekToken(tokenQueue, "("))
                        {
                            throw new WqlParseException("webexpress.webindex:wql.expected_token", PeekToken(tokenQueue) ?? token);
                        }

                        var bounds = ParseArguments(tokenQueue, ilaQueue, next);

                        if (bounds.Count != 2)
                        {
                            throw new WqlParseException("webexpress.webindex:wql.history_date", token);
                        }

                        (clause.From, clause.To) = (bounds[0], bounds[1]);
                        break;
                }
            }
        }

        /// <summary>
        /// Asks the history for the items a condition holds for.
        /// </summary>
        /// <param name="condition">The condition.</param>
        /// <param name="history">The condition as one on former values.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <exception cref="WqlPredicateException">The provider failed.</exception>
        private void BindHistory(WqlExpressionNodeFilterCondition<TIndexItem> condition, IWqlHistoryCondition<TIndexItem> history, List<WqlExpressionError> errors)
        {
            if (HistoryProvider is null)
            {
                errors.Add(CreateError("webexpress.webindex:wql.history_unsupported", condition.OperatorToken));

                return;
            }

            // the value of a function was never recorded, only that of the attribute it reads
            if (condition.Function is not null || !HistoryProvider.Supports(condition.Attribute.Name))
            {
                errors.Add(CreateError("webexpress.webindex:wql.history_attribute", condition.Function?.Token ?? condition.Attribute?.Token));

                return;
            }

            var values = condition switch
            {
                WqlExpressionNodeFilterConditionBinary<TIndexItem> binary => [binary.Parameter],
                WqlExpressionNodeFilterConditionSet<TIndexItem> set => set.Parameters ?? [],
                _ => []
            };

            // the history is asked once, so what it is compared with cannot depend on the item
            if (values.Concat(history.History.Parameters()).Any(x => !x.IsConstant))
            {
                errors.Add(CreateError("webexpress.webindex:wql.history_argument", condition.OperatorToken));

                return;
            }

            try
            {
                var clause = history.History;

                if (!TryReadMoment(clause.After ?? clause.From, out var from)
                    || !TryReadMoment(clause.Before ?? clause.To, out var until))
                {
                    errors.Add(CreateError("webexpress.webindex:wql.history_date", condition.OperatorToken));

                    return;
                }

                if (clause.After is not null)
                {
                    from = from.Value.AddTicks(1);
                }

                if (clause.To is not null)
                {
                    // the second bound belongs to the period, a date without a time with its whole day
                    until = IsWholeDay(clause.To) ? until.Value.AddDays(1) : until.Value.AddTicks(1);
                }

                (from, until) = (ToUniversal(from), ToUniversal(until));

                if (from >= until)
                {
                    errors.Add(CreateError("webexpress.webindex:wql.history_period", condition.OperatorToken));

                    return;
                }

                var query = new WqlHistoryQuery(condition.Attribute.Name, condition.Attribute.Type, CompileValueTest(condition, history),
                    from, until, CompileAuthorTest(clause.By));

                clause.Ids = HistoryProvider.Find(query)?.ToHashSet() ?? [];
            }
            catch (WqlPredicateArgumentException ex)
            {
                // the provider says itself what is wrong with the condition
                throw new WqlParseException(ex.MessageKey, condition.OperatorToken) { Arguments = ex.Arguments };
            }
            catch (Exception ex) when (IsArgumentFault(ex))
            {
                throw new WqlParseException("webexpress.webindex:wql.history_failed", condition.OperatorToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new WqlPredicateException(condition.Operator, ex);
            }
        }

        /// <summary>
        /// Reads the point in time a qualifier names.
        /// </summary>
        /// <param name="parameter">The parameter, or null where the qualifier is not given.</param>
        /// <param name="moment">The point in time, or null without a parameter.</param>
        /// <returns>False if the parameter is no point in time.</returns>
        private bool TryReadMoment(WqlExpressionNodeParameter<TIndexItem> parameter, out DateTime? moment)
        {
            moment = null;

            if (parameter is null)
            {
                return true;
            }

            if (parameter.GetExactValue() is { } value && WqlValueConverter.TryConvert(value, typeof(DateTime), Culture, out var converted) && converted is DateTime date)
            {
                moment = date;

                return true;
            }

            return false;
        }

        /// <summary>
        /// Returns whether a parameter names a day rather than a moment: a date written without
        /// a time, or day(). A written midnight is a moment.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <returns>True if it names a day.</returns>
        private bool IsWholeDay(WqlExpressionNodeParameter<TIndexItem> parameter)
        {
            return parameter.Function is WqlExpressionNodeFilterFunctionDay<TIndexItem>
                || parameter.GetExactValue() switch
                {
                    DateOnly => true,
                    // a date type accepts a written midnight, too
                    string text => !text.Contains(':') && WqlValueConverter.TryConvert(text, typeof(DateOnly), Culture, out _),
                    _ => false
                };
        }

        /// <summary>
        /// Returns a point in time as the history records it. One that knows to be local, such as
        /// the result of now(), is converted; a written one is taken as it stands.
        /// </summary>
        /// <param name="moment">The point in time, or null.</param>
        /// <returns>The point in time in UTC, or null.</returns>
        private static DateTime? ToUniversal(DateTime? moment)
        {
            return moment is { Kind: DateTimeKind.Local } local ? local.ToUniversalTime() : moment;
        }

        /// <summary>
        /// Compiles the test of a former value. The condition is built as an ordinary one whose
        /// attribute is replaced by the value, so <c>was</c> compares exactly like <c>=</c>.
        /// </summary>
        /// <param name="condition">The condition.</param>
        /// <param name="history">The condition as one on former values.</param>
        /// <returns>The test, or null where any change counts.</returns>
        private static Func<object, bool> CompileValueTest(WqlExpressionNodeFilterCondition<TIndexItem> condition, IWqlHistoryCondition<TIndexItem> history)
        {
            var type = condition.Attribute.Type;
            var value = Expression.Parameter(typeof(object), "value");
            Expression body;

            condition.Attribute.Substitute = Expression.Convert(value, type);

            try
            {
                body = history.ToValueTest(Expression.Parameter(typeof(TIndexItem), "x"));
            }
            finally
            {
                condition.Attribute.Substitute = null;
            }

            if (body is null)
            {
                return null;
            }

            var test = Expression.Lambda<Func<object, bool>>(body, value).Compile();
            var nullable = !type.IsValueType || Nullable.GetUnderlyingType(type) is not null;

            // an absent value is none of a type that has no null
            return x => (x is not null || nullable) && test(x);
        }

        /// <summary>
        /// Compiles the test of an author's name, which compares as <c>=</c> does on a text.
        /// </summary>
        /// <param name="parameter">The parameter of <c>by</c>, or null.</param>
        /// <returns>The test, or null for any author.</returns>
        private Func<string, bool> CompileAuthorTest(WqlExpressionNodeParameter<TIndexItem> parameter)
        {
            if (parameter is null)
            {
                return null;
            }

            var name = Expression.Parameter(typeof(string), "name");
            var written = parameter.GetExactValue();

            // nobody (currentUser() of an anonymous caller) made no change
            if (written is null)
            {
                return _ => false;
            }

            var test = Expression.Lambda<Func<string, bool>>
            (
                WqlExpressionBuilder.MatchText(name, Expression.Constant(WqlValueConverter.ToText(written), typeof(string)), WqlTextMatchMode.Phrase, 0, 0, Culture),
                name
            ).Compile();

            return x => x is not null && test(x);
        }
    }
}
