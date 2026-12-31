using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WebExpress.WebIndex.Wql.Condition;
using WebExpress.WebIndex.Wql.Function;
using WebExpress.WebIndex.Wql.Predicate;
using WebExpress.WebIndex.Wql.Ranking;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Implements a parser for the WQL query language. The parser reads an input string that
    /// contains a WQL query and returns a WQL object that represents the structure of the
    /// query. To use the parser, call the Parse method with the string to be parsed to get
    /// a WQL object. This object contains the structure of the WQL query and can be used
    /// to evaluate or process the query.
    /// </summary>
    /// <remarks>
    /// Grammar (BNF-like):
    /// <![CDATA[
    /// <WQL>                      ::= <Filter> <Order> <Partitioning> | ε
    /// <Filter>                   ::= <OrFilter> | ε
    /// <OrFilter>                 ::= <AndFilter> | <OrFilter> <OrOperator> <AndFilter>
    /// <AndFilter>                ::= <NotFilter> | <AndFilter> <AndOperator> <NotFilter>
    /// <NotFilter>                ::= "not" <NotFilter> | <PrimaryFilter>
    /// <PrimaryFilter>            ::= "(" <OrFilter> ")" | <TextFilter> | <Condition>
    /// <TextFilter>               ::= "~" <Parameter>
    /// <OrOperator>               ::= "or" | "||"
    /// <AndOperator>              ::= "and" | "&"
    /// <Condition>                ::= <Operand> <BinaryOperator> <Parameter> <ParameterOptions> | <Operand> <SetOperator> "(" <Parameter> <ParameterNext> ")" | <Operand> <SetOperator> <Function> | <Operand> <RangeOperator> <Parameter> "and" <Parameter>
    /// <Operand>                  ::= <Attribute> | <Function>
    /// <Attribute>                ::= <Name> | <Name> "." <Attribute>
    /// <Parameter>                ::= <Function> | <Literal> | <Attribute>
    /// <Literal>                  ::= <DoubleValue> | "null" | "true" | "false" | """ <QuotedValue> """ | "'" <QuotedValue> "'" | <StringValue>
    /// <ParameterOptions>         ::= <ParameterFuzzyOptions> | <ParameterDistanceOptions> | <ParameterFuzzyOptions> <ParameterDistanceOptions> | <ParameterDistanceOptions> <ParameterFuzzyOptions> | ε
    /// <ParameterFuzzyOptions>    ::= "~" <Number>
    /// <ParameterDistanceOptions> ::= ":" <Number>
    /// <Function>                 ::= <Name> "(" <Parameter> <ParameterNext> ")" | <Name> "(" ")"
    /// <ParameterNext>            ::= "," <Parameter> <ParameterNext> | ε
    /// <BinaryOperator>           ::= "=" | ">" | "<" | ">=" | "<=" | "!=" | "~" | "!~" | "is" | "is not" | "starts with" | "ends with" | "contains"
    /// <SetOperator>              ::= "in" | "not in"
    /// <RangeOperator>            ::= "between" | "not between"
    /// <Order>                    ::= "order" "by" <Attribute> <DescendingOrder> <OrderNext> | ε
    /// <OrderNext>                ::= "," <Attribute> <DescendingOrder> <OrderNext> | ε
    /// <DescendingOrder>          ::= "asc" | "desc" | ε
    /// <Partitioning>             ::= <Partitioning> <Partitioning> | <PartitioningOperator> <Number> | ε
    /// <PartitioningOperator>     ::= "take" | "skip"
    /// <Name>                     ::= [A-Za-z_][A-Za-z0-9_]+
    /// <StringValue>              ::= [A-Za-z0-9_@<>=~$%/!+.,;:\-]+
    /// <QuotedValue>              ::= any characters, the enclosing quotation mark written twice
    /// <DoubleValue>              ::= [+-]?[0-9]*[.]?[0-9]+
    /// <Number>                   ::= [0-9]+
    /// ]]>
    /// "and" binds stronger than "or", and chains of the same operator group from the left.
    /// The unquoted literals null, true and false are typed values; a quoted value is always
    /// a string. An unquoted word that names an attribute refers to that attribute. A function
    /// whose value is a set (<see cref="WqlExpressionNodeFilterFunctionSet{TIndexItem}"/>)
    /// stands only after a set operator, alone or within its list. A <c>TextFilter</c> is the short
    /// form of the predicate <see cref="TextPredicate"/> names, and is read only where one is named.
    /// </remarks>
    public partial class WqlParser<TIndexItem> : IWqlParser<TIndexItem>
        where TIndexItem : IIndexItem
    {
        [GeneratedRegex("^[0-9]+$", RegexOptions.Compiled)]
        private static partial Regex NumberRegex();

        [GeneratedRegex("^[+-]?[0-9]*[.]?[0-9]+$", RegexOptions.Compiled)]
        private static partial Regex DoubleRegex();

        // require tilde prefix to avoid ambiguity with plain numbers
        [GeneratedRegex("^~[0-9]+$", RegexOptions.Compiled)]
        private static partial Regex FuzzyRegex();

        // require colon prefix to avoid ambiguity and ensure correct slicing
        [GeneratedRegex("^:[0-9]+$", RegexOptions.Compiled)]
        private static partial Regex DistanceRegex();

        [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled)]
        private static partial Regex NameRegex();

        /// <summary>
        /// The name of a registered attribute: a word of letters of any script, digits and
        /// underscores, as the name of a field an application stores may carry umlauts.
        /// </summary>
        [GeneratedRegex(@"^[\p{L}_][\p{L}\p{M}\p{N}_]*$", RegexOptions.Compiled)]
        private static partial Regex AttributeNameRegex();

        /// <summary>
        /// Returns registered conditions keyed by their operator.
        /// </summary>
        private IDictionary<string, Type> Conditions { get; set; } = new SortedDictionary<string, Type>(new WqlParserLengthComparer());

        /// <summary>
        /// Returns registered functions keyed by their name.
        /// </summary>
        private IDictionary<string, Type> Functions { get; set; } = new SortedDictionary<string, Type>(new WqlParserLengthComparer());

        /// <summary>
        /// Returns the registered predicates by name.
        /// </summary>
        private Dictionary<string, IWqlPredicate<TIndexItem>> Predicates { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the names of the registered predicates, which a prompt offers where a
        /// condition may start.
        /// </summary>
        public IEnumerable<string> PredicateNames => Predicates.Keys;

        /// <summary>
        /// Returns the registered attributes by name.
        /// </summary>
        private Dictionary<string, IWqlAttribute<TIndexItem>> CustomAttributes { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the registered attributes, which a prompt offers besides the properties of
        /// the item.
        /// </summary>
        public IEnumerable<IWqlAttribute<TIndexItem>> RegisteredAttributes => CustomAttributes.Values;

        /// <summary>
        /// Returns the names of all registered functions, scalar and set functions alike. A
        /// prompt offers those not in <see cref="SetFunctionNames"/> where a value may stand.
        /// </summary>
        public IEnumerable<string> FunctionNames => Functions.Keys;

        /// <summary>
        /// Returns the names of the registered functions whose value is a set
        /// (<see cref="WqlExpressionNodeFilterFunctionSet{TIndexItem}"/>), which a prompt offers
        /// after in and not in.
        /// </summary>
        public IEnumerable<string> SetFunctionNames => Functions
            .Where(x => IsSetFunction(x.Value))
            .Select(x => x.Key);

        /// <summary>
        /// The operator that begins the short form of the text predicate.
        /// </summary>
        private const string TextOperator = "~";

        /// <summary>
        /// Gets or sets the name of the registered predicate a text operator without an attribute
        /// calls: with <c>fulltext</c>, <c>~ "server"</c> is <c>fulltext("server")</c>. The
        /// application decides what it searches; without a name, or while no predicate of that name
        /// is registered, a condition has to name its attribute.
        /// </summary>
        public string TextPredicate { get; set; }

        /// <summary>
        /// Returns whether a condition may start with the text operator, which a prompt then offers
        /// beside the attributes and the predicates.
        /// </summary>
        public bool AcceptsTextForm => TextPredicate is not null && Predicates.ContainsKey(TextPredicate);

        /// <summary>
        /// Gets or sets the ranking an order names, as in <c>order by relevance</c>, and a statement
        /// that searches a text without naming an order is sorted by. Without one a statement sorts
        /// by attributes only.
        /// </summary>
        public IWqlRanking<TIndexItem> Ranking { get; set; }

        /// <summary>
        /// Returns the token types a condition may start with. A predicate call is offered only
        /// where one is registered, so a parser without predicates prompts as before.
        /// </summary>
        private WqlExpressionType[] ConditionStarts => Predicates.Count > 0
            ? [WqlExpressionType.Attribute, WqlExpressionType.OpenParenthesis, WqlExpressionType.Predicate]
            : [WqlExpressionType.Attribute, WqlExpressionType.OpenParenthesis];

        /// <summary>
        /// Returns the culture used for parsing numeric values.
        /// </summary>
        public CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;

        /// <summary>
        /// Returns or sets the longest statement the parser accepts, in characters.
        /// </summary>
        /// <remarks>
        /// A statement usually arrives from a search field or a query parameter, that is from the
        /// network. The limit bounds the work a single request can cause in the tokenizer and the
        /// parser before any other limit is checked.
        /// </remarks>
        public int MaxInputLength { get; set; } = 16 * 1024;

        /// <summary>
        /// Returns or sets how deeply parentheses - groups, function calls and value lists - may
        /// be nested.
        /// </summary>
        /// <remarks>
        /// The parser descends recursively and so do the evaluation and the translation of the
        /// parsed tree. A stack overflow cannot be caught in .NET and ends the whole process, so
        /// a statement nested deeper than this is refused as an error before it is parsed.
        /// </remarks>
        public int MaxNestingDepth { get; set; } = 32;

        /// <summary>
        /// Returns or sets how many logical operators ("and", "or", "not") a statement may hold.
        /// </summary>
        /// <remarks>
        /// A chain of conditions becomes a tree that is as deep as the chain is long, and every
        /// "not" adds a level as well, so the number of operators bounds the depth of the tree
        /// the evaluation recurses through.
        /// </remarks>
        public int MaxLogicalOperators { get; set; } = 256;

        /// <summary>
        /// Returns available index attributes.
        /// </summary>
        protected IEnumerable<IndexFieldData> Attributes { get; private set; }

        /// <summary>
        /// Returns the index document abstraction.
        /// </summary>
        protected IIndexDocument<TIndexItem> IndexDocument { get; private set; }

        /// <summary>
        /// Initializes a new instance of the parser and registers default conditions and functions.
        /// </summary>
        public WqlParser()
        {
            // materialize once; the deferred enumeration would re-run the
            // reflection walk on every use
            Attributes = GetFieldData(typeof(TIndexItem)).ToList();

            RegisterCondition<WqlExpressionNodeFilterConditionBinaryEqual<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryLike<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryNotLike<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryGreaterThan<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryGreaterThanOrEqual<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryLessThan<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryLessThanOrEqual<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryNotEqual<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryIs<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryIsNot<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryStartsWith<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryEndsWith<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryContains<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionSetIn<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionSetNotIn<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionRangeBetween<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionRangeNotBetween<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryWas<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionBinaryWasNot<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionSetWasIn<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionSetWasNotIn<TIndexItem>>();
            RegisterCondition<WqlExpressionNodeFilterConditionChanged<TIndexItem>>();

            RegisterFunction<WqlExpressionNodeFilterFunctionDay<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionNow<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionUpper<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionLower<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionLen<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionTrim<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionYear<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionMonth<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionConcat<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionReplace<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionSubstring<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionCoalesce<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionNullIf<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionAbs<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionRound<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionFloor<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionCeil<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionDate<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionDateAdd<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionDateDiff<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionYearOf<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionMonthOf<TIndexItem>>();
            RegisterFunction<WqlExpressionNodeFilterFunctionDayOf<TIndexItem>>();
        }

        /// <summary>
        /// Performs an incremental lookahead analysis (ILA) over the given
        /// wql input. The method determines which portion of the input is syntactically
        /// valid so far and which tokens would be permissible at the current position.
        /// Semantic errors, such as an unknown attribute, do not stop the analysis, since a
        /// statement being typed passes through them on its way to a valid one. The predicates
        /// are not bound, so arguments a predicate would refuse are reported by
        /// <see cref="Parse(string)"/> only.
        /// </summary>
        /// <param name="input">The input WQL string.</param>
        /// <returns>
        /// An lookahead object that contains the results of the analysis, including
        /// valid tokens and expected next tokens.
        /// </returns>
        public IWqlLookahead Analyze(string input)
        {
            var ilaQueue = new Queue<WqlLookaheadToken>();

            try
            {
                EnsureWithinLength(input);

                var tokens = Tokenize(input);
                EnsureWithinLimits(tokens);

                // try parsing the current slice.
                // the predicates stay unbound: binding looks their ids up, which is work for the
                // statement that runs and not for every key typed into a prompt
                Parse(input, tokens, ilaQueue, [], false);
            }
            catch (Exception)
            {
                // parsing failed at token i → return lookahead info.
                return new WqlLookahead
                {
                    Items = ilaQueue,
                    IsValidSoFar = false
                };
            }

            return new WqlLookahead()
            {
                Items = ilaQueue,
                IsValidSoFar = true
            };
        }

        /// <summary>
        /// Parses an input WQL string into an abstract syntax tree representation. A syntax or
        /// semantic error is returned as part of the statement, whose execution is then
        /// rejected. A predicate that fails for a reason other than its arguments is no error
        /// of the statement, so that failure is passed on rather than read as an empty result.
        /// </summary>
        /// <param name="input">The input WQL string.</param>
        /// <returns>The parsed statement with possible error information.</returns>
        /// <exception cref="WqlPredicateException">A predicate failed while it bound its arguments.</exception>
        /// <exception cref="OperationCanceledException">A predicate was canceled while it bound its arguments.</exception>
        public IWqlStatement<TIndexItem> Parse(string input)
        {
            var ilaQueue = new Queue<WqlLookaheadToken>();
            var errors = new List<WqlExpressionError>();

            try
            {
                EnsureWithinLength(input);

                var tokens = Tokenize(input);
                EnsureWithinLimits(tokens);

                var statement = Parse(input, tokens, ilaQueue, errors, true);

                if (errors.Count > 0)
                {
                    statement.Error = errors[0];
                }

                return statement;
            }
            catch (WqlParseException ex)
            {
                return new WqlStatement<TIndexItem>(input)
                {
                    Culture = Culture,
                    Error = new WqlExpressionError()
                    {
                        Culture = Culture,
                        Message = ex.Message,
                        Arguments = ex.Arguments,
                        Position = ex.AtEnd ? input?.Length ?? 0 : ex.Token.FirstOrDefault()?.Offset ?? 0,
                        Length = ex.AtEnd ? 0 : ex.Token.FirstOrDefault()?.Length ?? 0
                    }
                };
            }
            catch (Exception ex) when (ex is not WqlPredicateException and not OperationCanceledException)
            {
                // a registered condition or function may fail in ways the parser cannot
                // foresee; the caller still receives a statement and not an exception
                return new WqlStatement<TIndexItem>(input)
                {
                    Culture = Culture,
                    Error = new WqlExpressionError()
                    {
                        Culture = Culture,
                        Message = "webexpress.webindex:wql.parse_failed"
                    }
                };
            }
        }

        /// <summary>
        /// Parses an input WQL string into an abstract syntax tree representation.
        /// </summary>
        /// <param name="input">The input WQL string.</param>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="bind">Whether the predicates are bound; an analysis reads the syntax only.</param>
        /// <returns>The parsed statement with possible error information.</returns>
        private WqlStatement<TIndexItem> Parse(string input, Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, bool bind)
        {
            var wql = new WqlStatement<TIndexItem>(input)
            {
                Culture = Culture,
                Ranking = Ranking
            };

            if (string.IsNullOrWhiteSpace(input))
            {
                ilaQueue.Enqueue(new WqlLookaheadToken(new WqlToken() { Value = "" }, WqlExpressionType.None)
                {
                    ExpectedNextTokens = [.. ConditionStarts, WqlExpressionType.Order, WqlExpressionType.PartitioningOperator]
                });

                return wql;
            }

            wql.Filter = ParseFilter(tokenQueue, ilaQueue, errors, bind);
            wql.Order = ParseOrder(tokenQueue, ilaQueue, errors, wql.Filter);
            wql.Partitioning = ParsePartitioning(tokenQueue, ilaQueue);

            if (tokenQueue.Count != 0)
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.unexpected_token",
                    PeekToken(tokenQueue)
                );
            }

            return wql;
        }

        /// <summary>
        /// Parses a filter expression.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="bind">Whether the predicates are bound; an analysis reads the syntax only.</param>
        /// <returns>The filter node or null.</returns>
        private WqlExpressionNodeFilter<TIndexItem> ParseFilter(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, bool bind)
        {
            if (PeekToken(tokenQueue, "order") ||
                PeekToken(tokenQueue, "orderby") ||
                PeekToken(tokenQueue, "take") ||
                PeekToken(tokenQueue, "skip"))
            {
                return null;
            }

            return ParseOr(tokenQueue, ilaQueue, errors, 0, bind);
        }

        /// <summary>
        /// Parses a chain of filters joined by "or". It binds weaker than "and", so it
        /// parses its operands as "and" chains and groups them from the left.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="deep">
        /// The number of enclosing parentheses, which decides whether a completed condition
        /// may be followed by a closing parenthesis or by the order and partitioning clauses.
        /// </param>
        /// <param name="bind">Whether the predicates are bound; an analysis reads the syntax only.</param>
        /// <returns>The filter node.</returns>
        private WqlExpressionNodeFilter<TIndexItem> ParseOr(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, int deep, bool bind)
        {
            var filter = ParseAnd(tokenQueue, ilaQueue, errors, deep, bind);

            while (PeekToken(tokenQueue, "or") || PeekToken(tokenQueue, "||"))
            {
                filter = new WqlExpressionNodeFilterBinary<TIndexItem>
                {
                    LeftFilter = filter,
                    LogicalOperator = ParseLogicalOperatorWithLookahead(tokenQueue, ilaQueue),
                    RightFilter = ParseAnd(tokenQueue, ilaQueue, errors, deep, bind)
                };
            }

            return filter;
        }

        /// <summary>
        /// Parses a chain of filters joined by "and", grouped from the left.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="deep">The number of enclosing parentheses.</param>
        /// <param name="bind">Whether the predicates are bound; an analysis reads the syntax only.</param>
        /// <returns>The filter node.</returns>
        private WqlExpressionNodeFilter<TIndexItem> ParseAnd(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, int deep, bool bind)
        {
            var filter = ParseNot(tokenQueue, ilaQueue, errors, deep, bind);

            while (PeekToken(tokenQueue, "and") || PeekToken(tokenQueue, "&"))
            {
                filter = new WqlExpressionNodeFilterBinary<TIndexItem>
                {
                    LeftFilter = filter,
                    LogicalOperator = ParseLogicalOperatorWithLookahead(tokenQueue, ilaQueue),
                    RightFilter = ParseNot(tokenQueue, ilaQueue, errors, deep, bind)
                };
            }

            return filter;
        }

        /// <summary>
        /// Parses a filter that may be negated by a leading "not".
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="deep">The number of enclosing parentheses.</param>
        /// <param name="bind">Whether the predicates are bound; an analysis reads the syntax only.</param>
        /// <returns>The filter node.</returns>
        private WqlExpressionNodeFilter<TIndexItem> ParseNot(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, int deep, bool bind)
        {
            if (!PeekToken(tokenQueue, "not"))
            {
                return ParsePrimary(tokenQueue, ilaQueue, errors, deep, bind);
            }

            var notToken = ReadToken(tokenQueue);

            ilaQueue.Enqueue(new WqlLookaheadToken(notToken, WqlExpressionType.LogicalOperator)
            {
                ExpectedNextTokens = ConditionStarts
            });

            return new WqlExpressionNodeFilterNot<TIndexItem>
            {
                NegatedFilter = ParseNot(tokenQueue, ilaQueue, errors, deep, bind)
            };
        }

        /// <summary>
        /// Parses a group in parentheses or a single condition.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="deep">The number of enclosing parentheses.</param>
        /// <param name="bind">Whether the predicates are bound; an analysis reads the syntax only.</param>
        /// <returns>The filter node.</returns>
        private WqlExpressionNodeFilter<TIndexItem> ParsePrimary(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, int deep, bool bind)
        {
            if (PeekToken(tokenQueue, "("))
            {
                var openToken = ReadToken(tokenQueue, "(");
                ilaQueue.Enqueue(new WqlLookaheadToken(openToken, WqlExpressionType.OpenParenthesis)
                {
                    ExpectedNextTokens = ConditionStarts
                });

                var filter = ParseOr(tokenQueue, ilaQueue, errors, deep + 1, bind);

                var closeToken = ReadToken(tokenQueue, ")")
                    ?? throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_close_parenthesis",
                        []
                    );

                ilaQueue.Enqueue(new WqlLookaheadToken(closeToken, WqlExpressionType.CloseParenthesis)
                {
                    ExpectedNextTokens = FilterFollowers(deep)
                });

                return filter;
            }

            // the text operator without an attribute stands for the call of the text predicate
            if (AcceptsTextForm && PeekToken(tokenQueue, TextOperator))
            {
                return new WqlExpressionNodeFilter<TIndexItem>
                {
                    Condition = ParseTextForm(Predicates[TextPredicate], tokenQueue, ilaQueue, FilterFollowers(deep), bind)
                };
            }

            // a predicate is a whole condition: it is followed by no operator and no value
            if (PeekFunctionCall(tokenQueue) && Predicates.TryGetValue(tokenQueue.Peek().Value ?? "", out var predicate))
            {
                return new WqlExpressionNodeFilter<TIndexItem>
                {
                    Condition = ParsePredicate(predicate, tokenQueue, ilaQueue, errors, FilterFollowers(deep), deep, bind)
                };
            }

            return new WqlExpressionNodeFilter<TIndexItem>
            {
                Condition = ParseHistoryCondition(tokenQueue, ilaQueue, errors, FilterFollowers(deep), bind)
            };
        }

        /// <summary>
        /// Parses the call of a predicate and binds it to its arguments.
        /// </summary>
        /// <param name="predicate">The called predicate.</param>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="followers">The token types that may follow the completed call.</param>
        /// <param name="deep">The number of enclosing parentheses.</param>
        /// <param name="bind">Whether the predicate is bound; an analysis reads the syntax only.</param>
        /// <returns>The condition the call stands for.</returns>
        private WqlExpressionNodeFilterConditionPredicate<TIndexItem> ParsePredicate(IWqlPredicate<TIndexItem> predicate, Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionType[] followers, int deep, bool bind)
        {
            var nameToken = ReadToken(tokenQueue);

            ilaQueue.Enqueue(new WqlLookaheadToken(nameToken, WqlExpressionType.Predicate)
            {
                ExpectedNextTokens = [WqlExpressionType.OpenParenthesis]
            });

            var errorCount = errors.Count;
            var nodes = ParsePredicateArguments(predicate, tokenQueue, ilaQueue, errors, followers, deep, bind);

            // a subquery with a semantic error cannot be executed; the error already refuses the
            // statement, so the predicate is not asked
            return BindPredicate(predicate, nameToken, nodes, false, bind && errors.Count == errorCount);
        }

        /// <summary>
        /// Parses the short form of the text predicate, <c>~ "server"</c>. It is bound by the same
        /// code as the call it stands for, so both forms find the same items and are refused for the
        /// same reasons.
        /// </summary>
        /// <param name="predicate">The predicate the short form calls.</param>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="followers">The token types that may follow the completed condition.</param>
        /// <param name="bind">Whether the predicate is bound; an analysis reads the syntax only.</param>
        /// <returns>The condition the short form stands for.</returns>
        private WqlExpressionNodeFilterConditionPredicate<TIndexItem> ParseTextForm(IWqlPredicate<TIndexItem> predicate, Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, WqlExpressionType[] followers, bool bind)
        {
            var operatorToken = ReadToken(tokenQueue);

            // the operator stands for the predicate and not for a comparison: a prompt would
            // otherwise look for the attribute before it
            ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.Predicate)
            {
                ExpectedNextTokens = [WqlExpressionType.Parameter, WqlExpressionType.Quotation]
            });

            return BindPredicate(predicate, operatorToken, [ParseParameter(tokenQueue, ilaQueue, true, followers)], true, bind);
        }

        /// <summary>
        /// Binds a predicate to the arguments of a call.
        /// </summary>
        /// <param name="predicate">The called predicate.</param>
        /// <param name="nameToken">The token that names the predicate, at which a refused call is reported.</param>
        /// <param name="nodes">The arguments: parameters and, for a subquery, filters.</param>
        /// <param name="shortForm">Whether the call was written in the short form.</param>
        /// <param name="bind">Whether the predicate is asked; otherwise the condition holds for no item.</param>
        /// <returns>The condition the call stands for.</returns>
        /// <exception cref="WqlParseException">The predicate refuses the arguments.</exception>
        /// <exception cref="WqlPredicateException">The predicate failed.</exception>
        private static WqlExpressionNodeFilterConditionPredicate<TIndexItem> BindPredicate(IWqlPredicate<TIndexItem> predicate, WqlToken nameToken, List<IWqlExpressionNode<TIndexItem>> nodes, bool shortForm, bool bind)
        {
            var isText = predicate is IWqlTextPredicate<TIndexItem>;
            var parameters = nodes.OfType<WqlExpressionNodeParameter<TIndexItem>>().ToList();

            // the condition is bound once, at parse time, so an argument has to be known by then
            if (parameters.Any(x => !x.IsConstant))
            {
                throw new WqlParseException("webexpress.webindex:wql.predicate_argument", nameToken);
            }

            // the arguments are computed for the binding, so a malformed call within them is
            // refused as it is anywhere else, before the predicate sees a value
            var fault = parameters.SelectMany(x => FunctionFaults(x.Function)).FirstOrDefault();

            if (fault.Message is not null)
            {
                throw new WqlParseException(fault.Message, fault.Token);
            }

            if (!bind)
            {
                return new WqlExpressionNodeFilterConditionPredicate<TIndexItem>(predicate.Name.ToLowerInvariant(), nodes, [], x => false, null)
                {
                    IsText = isText,
                    IsShortForm = shortForm
                };
            }

            var arguments = nodes.Select(ToPredicateArgument).ToArray();
            System.Linq.Expressions.Expression<Func<TIndexItem, bool>> condition;
            System.Linq.Expressions.Expression<Func<TIndexItem, bool>> prominent = null;
            HashSet<Guid> ids = null;

            try
            {
                if (predicate is IWqlIdPredicate<TIndexItem> idPredicate)
                {
                    ids = idPredicate.BindIds(arguments)?.ToHashSet();
                    condition = ids is not null ? IWqlIdPredicate<TIndexItem>.Contains(ids) : null;
                }
                else if (predicate is IWqlTextPredicate<TIndexItem> textPredicate)
                {
                    var hits = textPredicate.BindText(arguments);
                    condition = hits?.Condition;
                    prominent = hits?.Prominent;
                }
                else
                {
                    condition = predicate.Bind(arguments);
                }
            }
            catch (WqlPredicateArgumentException ex)
            {
                // the predicate says itself what is wrong with the call
                throw new WqlParseException(ex.MessageKey, nameToken) { Arguments = ex.Arguments };
            }
            catch (Exception ex) when (IsArgumentFault(ex))
            {
                throw new WqlParseException("webexpress.webindex:wql.predicate_failed", nameToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new WqlPredicateException(predicate.Name, ex);
            }

            return new WqlExpressionNodeFilterConditionPredicate<TIndexItem>(predicate.Name.ToLowerInvariant(), nodes, arguments, condition
                ?? throw new WqlParseException("webexpress.webindex:wql.predicate_failed", nameToken), ids, prominent)
            {
                IsText = isText,
                IsShortForm = shortForm
            };
        }

        /// <summary>
        /// Parses the parenthesized arguments of a predicate call. An argument is a constant or,
        /// where the predicate accepts one, a condition over the items
        /// (<see cref="WqlSubquery{TIndexItem}"/>).
        /// </summary>
        /// <param name="predicate">The called predicate.</param>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="followers">The token types that may follow the completed call.</param>
        /// <param name="deep">The number of enclosing parentheses.</param>
        /// <param name="bind">Whether the predicates of a subquery are bound.</param>
        /// <returns>The arguments: parameters and, for a subquery, filters.</returns>
        private List<IWqlExpressionNode<TIndexItem>> ParsePredicateArguments(IWqlPredicate<TIndexItem> predicate, Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionType[] followers, int deep, bool bind)
        {
            var nodes = new List<IWqlExpressionNode<TIndexItem>>();
            var openToken = ReadToken(tokenQueue, "(");

            WqlExpressionType[] starts(int index) => predicate.AcceptsSubquery(index)
                ? [.. ConditionStarts, WqlExpressionType.Parameter]
                : [WqlExpressionType.Parameter];

            ilaQueue.Enqueue(new WqlLookaheadToken(openToken, WqlExpressionType.OpenParenthesis)
            {
                ExpectedNextTokens = [.. starts(0), WqlExpressionType.Quotation, WqlExpressionType.CloseParenthesis]
            });

            if (!PeekToken(tokenQueue, ")"))
            {
                nodes.Add(ParseArgument());

                while (PeekToken(tokenQueue, ","))
                {
                    var separatorToken = ReadToken(tokenQueue, ",");

                    ilaQueue.Enqueue(new WqlLookaheadToken(separatorToken, WqlExpressionType.Separator)
                    {
                        ExpectedNextTokens = starts(nodes.Count)
                    });

                    nodes.Add(ParseArgument());
                }
            }

            if (!PeekToken(tokenQueue, ")"))
            {
                // at the end of the input the open parenthesis is what is left unclosed
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.expected_close_parenthesis",
                    PeekToken(tokenQueue) ?? openToken
                );
            }

            var closeToken = ReadToken(tokenQueue, ")");

            ilaQueue.Enqueue(new WqlLookaheadToken(closeToken, WqlExpressionType.CloseParenthesis)
            {
                ExpectedNextTokens = followers
            });

            return nodes;

            IWqlExpressionNode<TIndexItem> ParseArgument()
            {
                var conditional = predicate.AcceptsSubquery(nodes.Count);

                if (!conditional || !PeekSubquery(tokenQueue))
                {
                    var parameter = ParseParameter(tokenQueue, ilaQueue, true, ListFollowers);

                    // the function may still become the left side of a condition; one that reads
                    // the item has no value of its own and can become nothing else
                    if (conditional && parameter.Function is not (null or WqlExpressionNodeFilterFunctionSet<TIndexItem>))
                    {
                        ilaQueue.LastOrDefault()?.Expect(parameter.IsConstant
                            ? [WqlExpressionType.Operator, .. ListFollowers]
                            : [WqlExpressionType.Operator]);
                    }

                    return parameter;
                }

                var filter = ParseOr(tokenQueue, ilaQueue, errors, deep + 1, bind);

                // unlike a group, a subquery may be followed by the next argument
                if (ilaQueue.LastOrDefault() is { } last)
                {
                    last.Expect([.. last.ExpectedNextTokens, WqlExpressionType.Separator]);
                }

                return filter;
            }
        }

        /// <summary>
        /// Peeks whether the next argument of a predicate is a condition and not a value. A
        /// quoted text, a number, a single word and a function call standing alone are values;
        /// a predicate call, a group, a negation and whatever goes on behind its first operand
        /// are conditions. A word at the end of the input counts as the begin of a condition, so
        /// a prompt completes the attribute being typed.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>True if a condition follows, otherwise false.</returns>
        private bool PeekSubquery(Queue<WqlToken> tokenQueue)
        {
            var first = PeekToken(tokenQueue)?.Value;

            if (first is null or "\"" or "'" or "," or ")" || PeekToken(tokenQueue, DoubleRegex()))
            {
                return false;
            }

            if (first == "(" || PeekToken(tokenQueue, "not"))
            {
                return true;
            }

            if (!PeekFunctionCall(tokenQueue))
            {
                return tokenQueue.ElementAtOrDefault(1)?.Value is not ("," or ")");
            }

            if (Predicates.ContainsKey(first))
            {
                return true;
            }

            // what follows the closing parenthesis of the function tells its value from a
            // condition on it
            var depth = 0;
            var closed = false;

            foreach (var token in tokenQueue.Skip(1))
            {
                if (closed)
                {
                    return token.Value is not ("," or ")");
                }

                if (token.IsQuotedContent)
                {
                    continue;
                }

                depth += token.Value switch { "(" => 1, ")" => -1, _ => 0 };
                closed = depth == 0;
            }

            return false;
        }

        /// <summary>
        /// Returns the value a predicate receives for an argument. A number keeps the exact form
        /// it was written in, which a double would round for a large id; a whole number arrives
        /// as a long, the type an id or a count is read as.
        /// </summary>
        /// <param name="node">The constant argument, or the filter of a subquery.</param>
        /// <returns>The value, or the <see cref="WqlSubquery{TIndexItem}"/>.</returns>
        private static object ToPredicateArgument(IWqlExpressionNode<TIndexItem> node)
        {
            if (node is WqlExpressionNodeFilter<TIndexItem> filter)
            {
                return new WqlSubquery<TIndexItem>(filter);
            }

            var value = ((WqlExpressionNodeParameter<TIndexItem>)node).GetExactValue();

            return value is decimal number && number == decimal.Truncate(number) && number >= long.MinValue && number <= long.MaxValue
                ? (long)number
                : value;
        }

        /// <summary>
        /// Returns whether a predicate failed on its arguments - those it does not know, or those
        /// it read by a cast, a lookup or an index the call does not fit - rather than on itself.
        /// </summary>
        /// <param name="ex">The exception the predicate threw.</param>
        /// <returns>True if the call is at fault.</returns>
        private static bool IsArgumentFault(Exception ex)
        {
            return ex is ArgumentException or InvalidCastException or FormatException or OverflowException
                or KeyNotFoundException or IndexOutOfRangeException;
        }

        /// <summary>
        /// Parses the parenthesized arguments of a function call, from the opening to
        /// the closing parenthesis, and records them for the lookahead analysis.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="followers">The token types that may follow the completed call.</param>
        /// <returns>The arguments.</returns>
        private List<WqlExpressionNodeParameter<TIndexItem>> ParseArguments(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, WqlExpressionType[] followers)
        {
            var parameters = new List<WqlExpressionNodeParameter<TIndexItem>>();
            var openToken = ReadToken(tokenQueue, "(");

            ilaQueue.Enqueue(new WqlLookaheadToken(openToken, WqlExpressionType.OpenParenthesis)
            {
                ExpectedNextTokens = [WqlExpressionType.Parameter, WqlExpressionType.Quotation, WqlExpressionType.CloseParenthesis]
            });

            if (!PeekToken(tokenQueue, ")"))
            {
                parameters.Add(ParseParameter(tokenQueue, ilaQueue, true, ListFollowers));

                while (PeekToken(tokenQueue, ","))
                {
                    var separatorToken = ReadToken(tokenQueue, ",");

                    ilaQueue.Enqueue(new WqlLookaheadToken(separatorToken, WqlExpressionType.Separator)
                    {
                        ExpectedNextTokens = [WqlExpressionType.Parameter, WqlExpressionType.Function]
                    });

                    parameters.Add(ParseParameter(tokenQueue, ilaQueue, true, ListFollowers));
                }
            }

            if (!PeekToken(tokenQueue, ")"))
            {
                // at the end of the input the open parenthesis is what is left unclosed
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.expected_close_parenthesis",
                    PeekToken(tokenQueue) ?? openToken
                );
            }

            var closeToken = ReadToken(tokenQueue, ")");

            ilaQueue.Enqueue(new WqlLookaheadToken(closeToken, WqlExpressionType.CloseParenthesis)
            {
                ExpectedNextTokens = followers
            });

            return parameters;
        }

        /// <summary>
        /// Parses a logical operator and records it for the lookahead analysis.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <returns>The logical operator.</returns>
        private WqlExpressionLogicalOperator ParseLogicalOperatorWithLookahead(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue)
        {
            var logicalToken = PeekToken(tokenQueue);
            var logicalOperator = ParseLogicalOperator(tokenQueue);

            ilaQueue.Enqueue(new WqlLookaheadToken(logicalToken, WqlExpressionType.LogicalOperator)
            {
                ExpectedNextTokens = ConditionStarts
            });

            return logicalOperator;
        }

        /// <summary>
        /// The token types that may follow a value inside a parenthesized list - the values
        /// of a set condition or the arguments of a function.
        /// </summary>
        private static readonly WqlExpressionType[] ListFollowers = [WqlExpressionType.Separator, WqlExpressionType.CloseParenthesis];

        /// <summary>
        /// Returns the token types that may follow a completed condition. Inside a group only
        /// another condition or the end of the group may follow, since the order and
        /// partitioning clauses belong to the whole statement.
        /// </summary>
        /// <param name="deep">The number of enclosing parentheses.</param>
        /// <returns>The permissible followers.</returns>
        private static WqlExpressionType[] FilterFollowers(int deep)
        {
            return deep > 0
                ? [WqlExpressionType.LogicalOperator, WqlExpressionType.CloseParenthesis]
                : [WqlExpressionType.LogicalOperator, WqlExpressionType.Order, WqlExpressionType.PartitioningOperator];
        }

        /// <summary>
        /// Parses a single condition expression.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="followers">The token types that may follow the completed condition.</param>
        /// <returns>The condition node.</returns>
        private WqlExpressionNodeFilterCondition<TIndexItem> ParseCondition(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionType[] followers)
        {
            WqlExpressionNodeAttribute<TIndexItem> attribute = null;
            WqlExpressionNodeFilterFunction<TIndexItem> function = null;

            if (PeekFunctionCall(tokenQueue))
            {
                function = ParseFunction(tokenQueue, ilaQueue, [WqlExpressionType.Operator]);
            }
            else
            {
                attribute = ParseAttribute(tokenQueue, ilaQueue);
            }

            if (tokenQueue.Count == 0)
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.expected_operator",
                    ReadToken(tokenQueue)
                );
            }

            var condition = Conditions
                .FirstOrDefault(x => PeekToken(tokenQueue, x.Key?.Split(' ')));

            try
            {
                if (condition.Value is null || string.IsNullOrWhiteSpace(condition.Key))
                {
                    ilaQueue.Enqueue(new WqlLookaheadToken(PeekToken(tokenQueue), WqlExpressionType.Operator)
                    {
                        ExpectedNextTokens = [WqlExpressionType.Operator]
                    });

                    throw new WqlParseException
                    (
                        "webexpress.webindex:wql.condition_unknown",
                        ReadToken(tokenQueue)
                    );
                }

                var operationTokens = ReadToken(tokenQueue, condition.Key.Split(' ')).ToList();
                var operatorToken = new WqlTokenCombine(operationTokens);
                var instance = Activator.CreateInstance(condition.Value) as WqlExpressionNodeFilterCondition<TIndexItem>;

                if (instance is not null)
                {
                    instance.Culture = Culture;
                    instance.Attribute = attribute;
                    instance.Function = function;
                    instance.OperatorToken = operatorToken;
                }

                if (instance is IWqlHistoryCondition<TIndexItem>)
                {
                    followers = [.. followers, WqlExpressionType.HistoryQualifier];
                }

                if (instance is WqlExpressionNodeFilterConditionBinary<TIndexItem> binary)
                {
                    ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.Operator)
                    {
                        ExpectedNextTokens = [WqlExpressionType.Parameter]
                    });

                    binary.Parameter = ParseParameter(tokenQueue, ilaQueue, true, followers);
                    binary.Options = ParseParameterOptions(tokenQueue);
                }
                else if (instance is WqlExpressionNodeFilterConditionSet<TIndexItem> set)
                {
                    ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.Operator)
                    {
                        ExpectedNextTokens = SetFunctionNames.Any()
                            ? [WqlExpressionType.OpenParenthesis, WqlExpressionType.SetFunction]
                            : [WqlExpressionType.OpenParenthesis]
                    });

                    // a function whose value is a set may stand for the list: Team in currentGroups()
                    if (!PeekToken(tokenQueue, "(") && Functions.Any(x => PeekToken(tokenQueue, x.Key, "(")))
                    {
                        set.Parameters = [new WqlExpressionNodeParameter<TIndexItem>
                        {
                            Function = ParseFunction(tokenQueue, ilaQueue, followers)
                        }];

                        ValidateCondition(instance, errors);

                        return instance;
                    }

                    var parameters = new List<WqlExpressionNodeParameter<TIndexItem>>();
                    var openToken = ReadToken(tokenQueue, "(");

                    ilaQueue.Enqueue(new WqlLookaheadToken(openToken, WqlExpressionType.OpenParenthesis)
                    {
                        ExpectedNextTokens = [WqlExpressionType.Parameter]
                    });

                    parameters.Add(ParseParameter(tokenQueue, ilaQueue, true, ListFollowers));

                    while (PeekToken(tokenQueue, ","))
                    {
                        var separatorToken = ReadToken(tokenQueue, ",");

                        ilaQueue.Enqueue(new WqlLookaheadToken(separatorToken, WqlExpressionType.Separator)
                        {
                            ExpectedNextTokens = [WqlExpressionType.Parameter]
                        });

                        parameters.Add(ParseParameter(tokenQueue, ilaQueue, false, ListFollowers));
                    }

                    var closeToken = ReadToken(tokenQueue, ")");

                    ilaQueue.Enqueue(new WqlLookaheadToken(closeToken, WqlExpressionType.CloseParenthesis)
                    {
                        ExpectedNextTokens = followers
                    });

                    set.Parameters = parameters;
                }
                else if (instance is WqlExpressionNodeFilterConditionRange<TIndexItem> range)
                {
                    ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.Operator)
                    {
                        ExpectedNextTokens = [WqlExpressionType.Parameter]
                    });

                    // the "and" between the bounds belongs to the range and is consumed here,
                    // so it never reaches the logical operators
                    range.Lower = ParseParameter(tokenQueue, ilaQueue, true, [WqlExpressionType.LogicalOperator]);

                    var andToken = ReadToken(tokenQueue, "and");

                    ilaQueue.Enqueue(new WqlLookaheadToken(andToken, WqlExpressionType.LogicalOperator)
                    {
                        ExpectedNextTokens = [WqlExpressionType.Parameter]
                    });

                    range.Upper = ParseParameter(tokenQueue, ilaQueue, true, followers);
                }
                else if (instance is IWqlHistoryCondition<TIndexItem>)
                {
                    // changed compares with no value
                    ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.Operator)
                    {
                        ExpectedNextTokens = followers
                    });
                }
                else
                {
                    throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_binary_or_set_condition",
                        operationTokens
                    );
                }

                ValidateCondition(instance, errors);

                return instance;
            }
            catch (WqlParseException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.condition_unknown",
                    ReadToken(tokenQueue)
                );
            }
        }

        /// <summary>
        /// Parses a logical operator token into an enum value.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The logical operator.</returns>
        private static WqlExpressionLogicalOperator ParseLogicalOperator(Queue<WqlToken> tokenQueue)
        {
            var logicalOperatorToken = PeekToken(tokenQueue);
            var value = logicalOperatorToken?.Value?.ToLowerInvariant();

            if (value == "and")
            {
                ReadToken(tokenQueue, "and");
                return WqlExpressionLogicalOperator.And;
            }
            else if (value == "&")
            {
                ReadToken(tokenQueue, "&");
                return WqlExpressionLogicalOperator.And;
            }
            else if (value == "or")
            {
                ReadToken(tokenQueue, "or");
                return WqlExpressionLogicalOperator.Or;
            }
            else if (value == "||")
            {
                ReadToken(tokenQueue, "||");
                return WqlExpressionLogicalOperator.Or;
            }

            throw new WqlParseException
            (
                "webexpress.webindex:wql.expected_logicaloperator",
                logicalOperatorToken
            );
        }

        /// <summary>
        /// Parses an attribute reference. An unknown attribute is kept in the tree, so that
        /// the lookahead analysis can continue behind it; the semantic check reports it.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <returns>The attribute node.</returns>
        private WqlExpressionNodeAttribute<TIndexItem> ParseAttribute(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue)
        {
            var attributeToken = PeekToken(tokenQueue)
                ?? throw new WqlParseException
                (
                    "webexpress.webindex:wql.attribute_unknown",
                    (IWqlToken)null
                );

            ReadToken(tokenQueue);

            ilaQueue.Enqueue(new WqlLookaheadToken(attributeToken, WqlExpressionType.Attribute)
            {
                ExpectedNextTokens = [WqlExpressionType.Operator],
            });

            return CreateAttribute(attributeToken);
        }

        /// <summary>
        /// Creates the node of an attribute, resolved against the index item if possible, else
        /// against the registered attributes.
        /// </summary>
        /// <param name="token">The token that names the attribute.</param>
        /// <returns>The attribute node; its type is null if the name denotes neither a property
        /// nor a registered attribute.</returns>
        private WqlExpressionNodeAttribute<TIndexItem> CreateAttribute(WqlToken token)
        {
            var attribute = new WqlExpressionNodeAttribute<TIndexItem>
            {
                Name = token.Value,
                Token = token
            };

            if (TryResolveAttribute(token.Value, out var name, out var type))
            {
                attribute.Name = name;
                attribute.Type = type;
            }
            else if (FindAttribute(token.Value) is { } registered)
            {
                attribute.Name = registered.Name;
                attribute.Type = registered.Type;
                attribute.Registered = registered;
            }

            return attribute;
        }

        /// <summary>
        /// Resolves an attribute path against the index item.
        /// </summary>
        /// <param name="raw">The path as written, in any casing.</param>
        /// <param name="name">The path in the casing of the members.</param>
        /// <param name="type">The type of the property the path ends in.</param>
        /// <returns>True if the path denotes a property, otherwise false.</returns>
        private static bool TryResolveAttribute(string raw, out string name, out Type type)
        {
            name = null;
            type = null;

            if (string.IsNullOrWhiteSpace(raw) || !raw.Split('.').All(x => NameRegex().IsMatch(x)))
            {
                return false;
            }

            try
            {
                var path = WqlPropertyPath<TIndexItem>.Parse(raw);
                var property = path.Resolve(typeof(TIndexItem));

                if (property is null)
                {
                    return false;
                }

                name = path.ToString();
                // an object compares as the property it marks as its text
                type = (WqlPropertyMembers.TextOf(property.PropertyType) ?? property).PropertyType;

                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// Parses a parameter node which can be a function call, a number, a string, one of
        /// the literals null, true and false, or another attribute.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <param name="isScalar">
        /// Indicates whether the parameter is expected to be a scalar value.
        /// If false, the parser may accept or construct a list of values.
        /// </param>
        /// <param name="followers">The token types that may follow the completed parameter.</param>
        /// <returns>The parameter node.</returns>
        private WqlExpressionNodeParameter<TIndexItem> ParseParameter(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, bool isScalar, WqlExpressionType[] followers)
        {
            var functionOrValueToken = PeekToken(tokenQueue);
            var function = Functions
                .FirstOrDefault(x => PeekToken(tokenQueue, x.Key));

            if (tokenQueue.Count == 0)
            {
                throw new WqlParseException("webexpress.webindex:wql.expected_value", []) { AtEnd = true };
            }
            // a quotation mark followed by a quoted "(" is a value, not the call of a function
            // named after the quotation mark
            else if (functionOrValueToken?.Value is not ("\"" or "'")
                && PeekToken(tokenQueue, function.Key ?? functionOrValueToken?.Value, "("))
            {
                return new WqlExpressionNodeParameter<TIndexItem>
                {
                    Function = ParseFunction(tokenQueue, ilaQueue, followers)
                };
            }
            else if (PeekToken(tokenQueue, DoubleRegex()))
            {
                var parameter = new WqlExpressionNodeParameter<TIndexItem>
                {
                    Value = ParseNumberLiteral(tokenQueue)
                };

                // without its own lookahead entry a number would leave the prompt at the
                // token before it and offer another value instead of what may follow
                ilaQueue.Enqueue(new WqlLookaheadToken(functionOrValueToken, WqlExpressionType.Parameter)
                {
                    ExpectedNextTokens = followers
                });

                return parameter;
            }
            else if (functionOrValueToken?.Value == "\"" || functionOrValueToken?.Value == "'")
            {
                var quote = functionOrValueToken.Value;
                var openToken = ReadToken(tokenQueue);
                ilaQueue.Enqueue(new WqlLookaheadToken(openToken, WqlExpressionType.Quotation)
                {
                    ExpectedNextTokens = [WqlExpressionType.Parameter, WqlExpressionType.Quotation]
                });

                var valueToken = PeekToken(tokenQueue);
                var value = ParseStringValue(tokenQueue);

                if (valueToken is null)
                {
                    throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_terminated_string_token",
                        [openToken]
                    );
                }

                var parameter = new WqlExpressionNodeParameter<TIndexItem>
                {
                    Value = new WqlExpressionNodeValue<TIndexItem>()
                    {
                        Culture = Culture,
                        // an empty pair of quotation marks is the empty string, not null
                        StringValue = value ?? "",
                        Token = valueToken
                    }
                };

                ilaQueue.Enqueue(new WqlLookaheadToken(valueToken, WqlExpressionType.Parameter)
                {
                    ExpectedNextTokens = [WqlExpressionType.Quotation]
                });

                if (!PeekToken(tokenQueue, quote))
                {
                    ilaQueue.Enqueue(new WqlLookaheadToken(new WqlTokenCombine(openToken, valueToken), WqlExpressionType.Parameter)
                    {
                        ExpectedNextTokens = isScalar
                            ? [WqlExpressionType.Parameter, WqlExpressionType.Separator]
                            : [WqlExpressionType.Parameter]
                    });

                    throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_terminated_string_token",
                        functionOrValueToken
                    );
                }

                var closeToken = ReadToken(tokenQueue);
                ilaQueue.Enqueue(new WqlLookaheadToken(closeToken, WqlExpressionType.Quotation)
                {
                    ExpectedNextTokens = followers
                });

                return parameter;
            }
            else if (functionOrValueToken?.Value == ",")
            {
                // a separator stands where the value is missing; a comma as value is quoted
                throw new WqlParseException("webexpress.webindex:wql.expected_value", functionOrValueToken);
            }
            else if (functionOrValueToken?.Value is "(" or ")" ||
                functionOrValueToken?.Value?.ToLowerInvariant() is "and" or "&" or "or" or "||")
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.unexpected_token",
                    functionOrValueToken
                );
            }
            else
            {
                var token = ReadToken(tokenQueue);

                ilaQueue.Enqueue(new WqlLookaheadToken(token, WqlExpressionType.Parameter)
                {
                    ExpectedNextTokens = followers
                });

                return ParseUnquotedParameter(token);
            }
        }

        /// <summary>
        /// Interprets an unquoted value. The words null, true and false are typed literals, a
        /// word that names an attribute refers to that attribute, and everything else is a
        /// string - quoting a value keeps it a string in every case.
        /// </summary>
        /// <param name="token">The token of the value.</param>
        /// <returns>The parameter node.</returns>
        private WqlExpressionNodeParameter<TIndexItem> ParseUnquotedParameter(WqlToken token)
        {
            var value = new WqlExpressionNodeValue<TIndexItem>()
            {
                Culture = Culture,
                Token = token
            };

            switch (token.Value?.ToLowerInvariant())
            {
                case "null":
                    return new WqlExpressionNodeParameter<TIndexItem> { Value = value };
                case "true":
                    value.BoolValue = true;
                    return new WqlExpressionNodeParameter<TIndexItem> { Value = value };
                case "false":
                    value.BoolValue = false;
                    return new WqlExpressionNodeParameter<TIndexItem> { Value = value };
            }

            if (TryResolveAttribute(token.Value, out _, out _) || FindAttribute(token.Value) is not null)
            {
                return new WqlExpressionNodeParameter<TIndexItem>
                {
                    Attribute = CreateAttribute(token)
                };
            }

            value.StringValue = token.Value;

            return new WqlExpressionNodeParameter<TIndexItem> { Value = value };
        }

        /// <summary>
        /// Parses optional parameter options (similarity and distance).
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The options node.</returns>
        private static WqlExpressionNodeParameterOption<TIndexItem> ParseParameterOptions(Queue<WqlToken> tokenQueue)
        {
            var options = new WqlExpressionNodeParameterOption<TIndexItem>();
            var tokens = new List<IWqlToken>();

            // the grammar admits both orders of the two modifiers, each at most once
            while (true)
            {
                // fuzzy can be written as "~" <number> or as a single token "~<number>"
                if (PeekToken(tokenQueue, FuzzyRegex()) || PeekToken(tokenQueue, "~"))
                {
                    var (token, number) = ReadParameterOption(tokenQueue, FuzzyRegex(), "webexpress.webindex:wql.expected_similarity");

                    if (options.Similarity.HasValue)
                    {
                        throw new WqlParseException("webexpress.webindex:wql.duplicate_option", token);
                    }

                    tokens.AddRange(number == token ? [token] : [token, number]);
                    options.Similarity = ParseSimilarity(number, number == token ? token.Value[1..] : number.Value);
                }
                // distance can be written as ":" <number> or as a single token ":<number>"
                else if (PeekToken(tokenQueue, DistanceRegex()) || PeekToken(tokenQueue, ":"))
                {
                    var (token, number) = ReadParameterOption(tokenQueue, DistanceRegex(), "webexpress.webindex:wql.expected_distance");

                    if (options.Distance.HasValue)
                    {
                        throw new WqlParseException("webexpress.webindex:wql.duplicate_option", token);
                    }

                    tokens.AddRange(number == token ? [token] : [token, number]);
                    options.Distance = ParseDistance(number, number == token ? token.Value[1..] : number.Value);
                }
                else
                {
                    break;
                }
            }

            options.Tokens = tokens;

            return options;
        }

        /// <summary>
        /// Reads a modifier written either as one token, such as "~80", or as its sign followed
        /// by the number, such as "~ 80".
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="combined">The pattern of the modifier written as one token.</param>
        /// <param name="expected">The message key when the number is missing.</param>
        /// <returns>
        /// The token of the sign and the token of the number, which are the same token when the
        /// modifier is written as one.
        /// </returns>
        private static (WqlToken Token, WqlToken Number) ReadParameterOption(Queue<WqlToken> tokenQueue, Regex combined, string expected)
        {
            if (PeekToken(tokenQueue, combined))
            {
                var token = ReadToken(tokenQueue, combined);

                return (token, token);
            }

            var sign = ReadToken(tokenQueue);

            if (!PeekToken(tokenQueue, NumberRegex()))
            {
                throw new WqlParseException(expected, sign);
            }

            return (sign, ReadToken(tokenQueue, NumberRegex()));
        }

        /// <summary>
        /// Parses a function invocation and its parameters.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <param name="followers">The token types that may follow the completed invocation.</param>
        /// <returns>The function node.</returns>
        private WqlExpressionNodeFilterFunction<TIndexItem> ParseFunction(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, WqlExpressionType[] followers)
        {
            var function = Functions
                .FirstOrDefault(x => PeekToken(tokenQueue, x.Key));
            var nameToken = ReadToken(tokenQueue);

            if (nameToken is null)
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.expected_function",
                    []
                );
            }

            ilaQueue.Enqueue(new WqlLookaheadToken(nameToken, IsSetFunction(function.Value) ? WqlExpressionType.SetFunction : WqlExpressionType.Function)
            {
                ExpectedNextTokens = [WqlExpressionType.OpenParenthesis]
            });

            try
            {
                if (Activator.CreateInstance(function.Value) is not WqlExpressionNodeFilterFunction<TIndexItem> instance)
                {
                    throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_function",
                        []
                    );
                }

                instance.Token = nameToken;
                instance.Parameters = ParseArguments(tokenQueue, ilaQueue, followers);

                return instance;
            }
            catch (WqlParseException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.function_unknown",
                    nameToken
                );
            }
        }

        /// <summary>
        /// Parses an order-by clause.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="filter">The filter of the statement, which a ranking judges the items by.</param>
        /// <returns>The order node or null.</returns>
        private WqlExpressionNodeOrder<TIndexItem> ParseOrder(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionNodeFilter<TIndexItem> filter)
        {
            IWqlToken orderToken;

            if (PeekToken(tokenQueue, "order", "by"))
            {
                orderToken = new WqlTokenCombine(ReadToken(tokenQueue, "order"), ReadToken(tokenQueue, "by"));
            }
            else if (PeekToken(tokenQueue, "orderby") || PeekToken(tokenQueue, "order"))
            {
                orderToken = ReadToken(tokenQueue);
            }
            else
            {
                return null;
            }

            var attributes = new List<WqlExpressionNodeOrderAttribute<TIndexItem>>();
            var i = 0;

            ilaQueue.Enqueue(new WqlLookaheadToken(orderToken, WqlExpressionType.Order)
            {
                ExpectedNextTokens = [WqlExpressionType.Attribute]
            });

            attributes.Add(ParseOrderAttribute(tokenQueue, i++, ilaQueue, errors, filter));

            while (PeekToken(tokenQueue, ","))
            {
                var separatorToken = ReadToken(tokenQueue, ",");

                ilaQueue.Enqueue(new WqlLookaheadToken(separatorToken, WqlExpressionType.Separator)
                {
                    ExpectedNextTokens = [WqlExpressionType.Attribute]
                });

                attributes.Add(ParseOrderAttribute(tokenQueue, i++, ilaQueue, errors, filter));
            }

            return new WqlExpressionNodeOrder<TIndexItem> { Attributes = attributes };
        }

        /// <summary>
        /// Parses a single order attribute with optional direction.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="position">The attribute position in the order list.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="filter">The filter of the statement, which a ranking judges the items by.</param>
        /// <returns>The order attribute node.</returns>
        private WqlExpressionNodeOrderAttribute<TIndexItem> ParseOrderAttribute(Queue<WqlToken> tokenQueue, int position, Queue<WqlLookaheadToken> ilaQueue, List<WqlExpressionError> errors, WqlExpressionNodeFilter<TIndexItem> filter)
        {
            var attributeToken = PeekToken(tokenQueue)
                ?? throw new WqlParseException
                (
                    "webexpress.webindex:wql.attribute_unknown",
                    (IWqlToken)null
                );

            ReadToken(tokenQueue);

            var attribute = CreateAttribute(attributeToken);
            // the name of the ranking stays available whatever attributes an application registers,
            // while a property of the item cannot be renamed for it
            var ranking = Ranking is not null
                && string.Equals(attributeToken.Value, Ranking.Name, StringComparison.OrdinalIgnoreCase)
                && !TryResolveAttribute(attributeToken.Value, out _, out _)
                ? Ranking
                : null;

            if (attribute.Type is null && ranking is null)
            {
                errors.Add(CreateError("webexpress.webindex:wql.attribute_unknown", attributeToken));
            }

            ilaQueue.Enqueue(new WqlLookaheadToken(attributeToken, WqlExpressionType.Attribute)
            {
                ExpectedNextTokens = [WqlExpressionType.Separator, WqlExpressionType.OrderDirection, WqlExpressionType.PartitioningOperator],
            });

            var descending = ParseDescendingOrder(tokenQueue, ilaQueue);

            return new WqlExpressionNodeOrderAttribute<TIndexItem>
            {
                Attribute = attribute,
                Descending = descending == true,
                Ascending = descending == false,
                Ranking = ranking,
                Filter = filter,
                Position = position
            };
        }

        /// <summary>
        /// Parses an optional descending/ascending direction.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">The lookahead token queue.</param>
        /// <returns>True if descending, false if ascending, null if no direction is written.</returns>
        private static bool? ParseDescendingOrder(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue)
        {
            if (PeekToken(tokenQueue, "asc"))
            {
                var orderToken = ReadToken(tokenQueue, "asc");

                ilaQueue.Enqueue(new WqlLookaheadToken(orderToken, WqlExpressionType.OrderDirection)
                {
                    ExpectedNextTokens = [WqlExpressionType.PartitioningOperator],
                });

                return false;
            }
            else if (PeekToken(tokenQueue, "desc"))
            {
                var orderToken = ReadToken(tokenQueue, "desc");

                ilaQueue.Enqueue(new WqlLookaheadToken(orderToken, WqlExpressionType.OrderDirection)
                {
                    ExpectedNextTokens = [WqlExpressionType.PartitioningOperator],
                });

                return true;
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// Parses a partitioning clause (skip/take).
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <returns>The partitioning node or null.</returns>
        private static WqlExpressionNodePartitioning<TIndexItem> ParsePartitioning(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue)
        {
            var function = new List<WqlExpressionNodePartitioningFunction<TIndexItem>>();

            if (!PeekToken(tokenQueue, "take") && !PeekToken(tokenQueue, "skip"))
            {
                return null;
            }

            while (PeekToken(tokenQueue, "take") || PeekToken(tokenQueue, "skip"))
            {
                var op = ParsePartitioningOperator(tokenQueue, ilaQueue);

                var valueToken = PeekToken(tokenQueue)
                    ?? throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_value",
                        []
                    );

                var number = ParseNumberValue(tokenQueue);

                ilaQueue.Enqueue(new WqlLookaheadToken(valueToken, WqlExpressionType.Partitioning)
                {
                    ExpectedNextTokens = [WqlExpressionType.PartitioningOperator],
                });

                function.Add(new WqlExpressionNodePartitioningFunction<TIndexItem>()
                {
                    Operator = op,
                    Value = number
                });
            }

            return new WqlExpressionNodePartitioning<TIndexItem>()
            {
                PartitioningFunctions = function
            };
        }

        /// <summary>
        /// Parses a partitioning operator token.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="ilaQueue">
        /// The incremental lookahead analysis stack to record the attribute token.
        /// </param>
        /// <returns>The partitioning operator.</returns>
        private static WqlExpressionNodePartitioningOperator ParsePartitioningOperator(Queue<WqlToken> tokenQueue, Queue<WqlLookaheadToken> ilaQueue)
        {
            var partitioningOperatorToken = PeekToken(tokenQueue);

            if (PeekToken(tokenQueue, "take"))
            {
                var operatorToken = ReadToken(tokenQueue, "take");

                ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.PartitioningOperator)
                {
                    ExpectedNextTokens = [WqlExpressionType.Partitioning],
                });

                return WqlExpressionNodePartitioningOperator.Take;
            }
            else if (PeekToken(tokenQueue, "skip"))
            {
                var operatorToken = ReadToken(tokenQueue, "skip");

                ilaQueue.Enqueue(new WqlLookaheadToken(operatorToken, WqlExpressionType.PartitioningOperator)
                {
                    ExpectedNextTokens = [WqlExpressionType.Partitioning],
                });

                return WqlExpressionNodePartitioningOperator.Skip;
            }

            throw new WqlParseException
            (
                "webexpress.webindex:wql.expected_skip_or_take",
                partitioningOperatorToken
            );
        }

        /// <summary>
        /// Parses a string literal or unquoted string token.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The string value.</returns>
        private static string ParseStringValue(Queue<WqlToken> tokenQueue)
        {
            var valueToken = ReadToken(tokenQueue);

            return valueToken?.Value;
        }

        /// <summary>
        /// Parses a number literal. The grammar writes an unquoted number with a decimal point
        /// whatever the parser's culture, so it is read invariantly; a comma would separate
        /// tokens, and a culture that groups digits with a point would read 12.5 as 125. Text
        /// in quotes remains subject to the culture. Besides the double, the number is kept as
        /// a decimal where possible, so that integers beyond the precision of a double convert
        /// exactly.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The value node.</returns>
        private WqlExpressionNodeValue<TIndexItem> ParseNumberLiteral(Queue<WqlToken> tokenQueue)
        {
            var token = PeekToken(tokenQueue);
            var number = ParseDoubleValue(tokenQueue);

            return new WqlExpressionNodeValue<TIndexItem>()
            {
                Culture = Culture,
                NumberValue = number,
                DecimalValue = decimal.TryParse(token.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) ? exact : null,
                Token = token
            };
        }

        /// <summary>
        /// Parses a double-precision number in the invariant format of the grammar.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The numeric value.</returns>
        private double ParseDoubleValue(Queue<WqlToken> tokenQueue)
        {
            var token = ReadToken(tokenQueue, DoubleRegex());

            try
            {
                return double.Parse(token.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                throw new WqlParseException
                (
                    "webexpress.webindex:wql.parse.exception",
                    token
                );
            }
        }

        /// <summary>
        /// Parses an integer number.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The integer value.</returns>
        /// <exception cref="WqlParseException">The value is no number or exceeds the range of an integer.</exception>
        private static int ParseNumberValue(Queue<WqlToken> tokenQueue)
        {
            var token = ReadToken(tokenQueue, NumberRegex());

            if (!int.TryParse(token?.Value, out var number))
            {
                throw new WqlParseException("webexpress.webindex:wql.parse.exception", token);
            }

            return number;
        }

        /// <summary>
        /// Parses the value of a fuzzy similarity option. The similarity is a percentage: 1 to 99
        /// searches fuzzily, 0 and 100 match exactly. A value outside of that range has no
        /// meaning, and interpreting it - as an exact search, say - would hand the caller results
        /// for a query other than the one written, so it is refused.
        /// </summary>
        /// <param name="token">The token that carries the value, reported on failure.</param>
        /// <param name="digits">The digits of the value.</param>
        /// <returns>The similarity in percent.</returns>
        /// <exception cref="WqlParseException">The value lies outside of 0 to 100.</exception>
        private static uint ParseSimilarity(WqlToken token, string digits)
        {
            if (!uint.TryParse(digits, out var similarity) || similarity > 100)
            {
                throw new WqlParseException("webexpress.webindex:wql.invalid_similarity", token);
            }

            return similarity;
        }

        /// <summary>
        /// Parses the value of a distance option. The pattern of the token admits any number of
        /// digits, so a value beyond the range of a distance is refused as a syntax error rather
        /// than surfacing as an overflow the caller does not expect from a query.
        /// </summary>
        /// <param name="token">The token that carries the value, reported on failure.</param>
        /// <param name="digits">The digits of the value.</param>
        /// <returns>The distance in words.</returns>
        /// <exception cref="WqlParseException">The value exceeds the range of a distance.</exception>
        private static uint ParseDistance(WqlToken token, string digits)
        {
            if (!uint.TryParse(digits, out var distance))
            {
                throw new WqlParseException("webexpress.webindex:wql.invalid_distance", token);
            }

            return distance;
        }

        /// <summary>
        /// Checks a condition once it is built, for errors the grammar cannot express: an
        /// unknown attribute, a literal that does not convert into the type of the attribute,
        /// options on an operator without a text meaning, a value other than null, true or
        /// false after is and is not, and a function called with too few or too many
        /// arguments. Every error is reported with its position in the statement.
        /// </summary>
        /// <param name="condition">The condition.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        private void ValidateCondition(WqlExpressionNodeFilterCondition<TIndexItem> condition, List<WqlExpressionError> errors)
        {
            if (condition.Attribute is not null && condition.Attribute.Type is null)
            {
                // the remaining checks depend on the type of the attribute
                errors.Add(CreateError("webexpress.webindex:wql.attribute_unknown", condition.Attribute.Token));

                return;
            }

            ValidateFunction(condition.Function, errors);

            if (condition.Function is WqlExpressionNodeFilterFunctionSet<TIndexItem>)
            {
                // a set has no value a condition could compare
                errors.Add(CreateError("webexpress.webindex:wql.function_set_misplaced", condition.Function.Token));
            }

            var leftType = condition.LeftType;

            switch (condition)
            {
                case WqlExpressionNodeFilterConditionBinary<TIndexItem> binary:
                    {
                        if (binary.RequiresText && !IsTextType(leftType))
                        {
                            errors.Add(CreateError("webexpress.webindex:wql.text_required", binary.OperatorToken));
                        }

                        if ((binary.Options?.Similarity.HasValue == true || binary.Options?.Distance.HasValue == true) && !binary.AcceptsOptions)
                        {
                            errors.Add(CreateError("webexpress.webindex:wql.option_not_applicable", binary.Options.Tokens?.FirstOrDefault()));
                        }

                        if (binary is WqlExpressionNodeFilterConditionBinaryIs<TIndexItem> or WqlExpressionNodeFilterConditionBinaryIsNot<TIndexItem>)
                        {
                            ValidateIsValue(binary.Parameter, leftType, binary.OperatorToken, errors);
                        }
                        else
                        {
                            ValidateParameter(binary.Parameter, binary.RequiresText ? typeof(string) : leftType, errors);
                        }

                        break;
                    }
                case WqlExpressionNodeFilterConditionSet<TIndexItem> set:
                    {
                        foreach (var parameter in set.Parameters ?? [])
                        {
                            ValidateParameter(parameter, leftType, errors, true);
                        }

                        break;
                    }
                case WqlExpressionNodeFilterConditionRange<TIndexItem> range:
                    {
                        ValidateParameter(range.Lower, leftType, errors);
                        ValidateParameter(range.Upper, leftType, errors);

                        break;
                    }
            }
        }

        /// <summary>
        /// Checks the value after is or is not: null on every attribute, true and false on a
        /// boolean one.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <param name="leftType">The type of the left-hand side.</param>
        /// <param name="operatorToken">The operator, reported if the value is missing.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        private void ValidateIsValue(WqlExpressionNodeParameter<TIndexItem> parameter, Type leftType, IWqlToken operatorToken, List<WqlExpressionError> errors)
        {
            var value = parameter?.Function is null && parameter?.Attribute is null ? parameter?.Value : null;
            var type = Nullable.GetUnderlyingType(leftType ?? typeof(object)) ?? leftType;
            var valid = value is not null &&
                (value.IsNull || value.BoolValue.HasValue && (type == typeof(bool) || type == typeof(object)));

            if (!valid)
            {
                errors.Add(CreateError("webexpress.webindex:wql.invalid_is_value", value?.Token ?? operatorToken));
            }
        }

        /// <summary>
        /// Checks that a literal converts into the type it is compared with, and checks the
        /// functions within the parameter.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <param name="targetType">The type of the left-hand side.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        /// <param name="isList">
        /// True if the parameter is a value of the list of <c>in</c> or <c>not in</c>, the only
        /// place a function whose value is a set may stand.
        /// </param>
        private void ValidateParameter(WqlExpressionNodeParameter<TIndexItem> parameter, Type targetType, List<WqlExpressionError> errors, bool isList = false)
        {
            if (parameter is null)
            {
                return;
            }

            if (parameter.Function is not null)
            {
                if (!isList && parameter.Function is WqlExpressionNodeFilterFunctionSet<TIndexItem>)
                {
                    errors.Add(CreateError("webexpress.webindex:wql.function_set_misplaced", parameter.Function.Token));
                }

                ValidateFunction(parameter.Function, errors);

                return;
            }

            if (parameter.Attribute is not null || parameter.Value is null || parameter.Value.IsNull ||
                targetType is null || targetType == typeof(object))
            {
                // a null literal compares with every type, since null propagates through paths
                return;
            }

            if (!WqlValueConverter.TryConvert(parameter.Value.GetExactValue(), targetType, Culture, out _))
            {
                errors.Add(CreateError("webexpress.webindex:wql.literal_not_convertible", parameter.Value.Token));
            }
        }

        /// <summary>
        /// Checks a function and the functions nested in it.
        /// </summary>
        /// <param name="function">The function, or null.</param>
        /// <param name="errors">The list that collects the semantic errors.</param>
        private void ValidateFunction(WqlExpressionNodeFilterFunction<TIndexItem> function, List<WqlExpressionError> errors)
        {
            foreach (var (message, token) in FunctionFaults(function))
            {
                errors.Add(CreateError(message, token));
            }
        }

        /// <summary>
        /// Finds what is wrong with a function and the functions nested in it: a number of
        /// arguments outside its arity, and constant arguments outside the range the function
        /// is defined for. The range is asked only of a call whose arguments are all sound, as
        /// the arguments are computed for the question.
        /// </summary>
        /// <param name="function">The function, or null.</param>
        /// <returns>The message key and the token of the function, per fault.</returns>
        private static IEnumerable<(string Message, IWqlToken Token)> FunctionFaults(WqlExpressionNodeFilterFunction<TIndexItem> function)
        {
            if (function is null)
            {
                yield break;
            }

            var parameters = function.Parameters?.ToList() ?? [];
            var sound = true;

            if (parameters.Count < function.MinArguments || parameters.Count > function.MaxArguments)
            {
                sound = false;

                yield return ("webexpress.webindex:wql.function_arity", function.Token);
            }

            foreach (var parameter in parameters)
            {
                if (parameter.Function is WqlExpressionNodeFilterFunctionSet<TIndexItem>)
                {
                    // a function computes with values, not with sets
                    sound = false;

                    yield return ("webexpress.webindex:wql.function_set_misplaced", parameter.Function.Token);
                }

                foreach (var fault in FunctionFaults(parameter.Function))
                {
                    sound = false;

                    yield return fault;
                }
            }

            if (sound && function is WqlExpressionNodeFilterFunctionScalar<TIndexItem> scalar && parameters.All(x => x.IsConstant) &&
                !scalar.Accepts([.. parameters.Select(x => x.GetExactValue())]))
            {
                yield return ("webexpress.webindex:wql.function_argument_range", function.Token);
            }
        }

        /// <summary>
        /// Determines whether a registered function type yields a set.
        /// </summary>
        /// <param name="functionType">The function type, or null.</param>
        /// <returns>True for a <see cref="WqlExpressionNodeFilterFunctionSet{TIndexItem}"/>.</returns>
        private static bool IsSetFunction(Type functionType)
        {
            return functionType is not null && typeof(WqlExpressionNodeFilterFunctionSet<TIndexItem>).IsAssignableFrom(functionType);
        }

        /// <summary>
        /// Determines whether a type is text, or a function value whose type is only known
        /// when it runs.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>True for string and object, otherwise false.</returns>
        private static bool IsTextType(Type type)
        {
            return type == typeof(string) || type == typeof(object);
        }

        /// <summary>
        /// Creates a semantic error located at a token.
        /// </summary>
        /// <param name="message">The message key.</param>
        /// <param name="token">The token in error, or null.</param>
        /// <returns>The error.</returns>
        private WqlExpressionError CreateError(string message, IWqlToken token)
        {
            return new WqlExpressionError()
            {
                Culture = Culture,
                Message = message,
                Position = token?.Offset ?? 0,
                Length = token?.Length ?? 0
            };
        }

        /// <summary>
        /// Refuses a statement longer than <see cref="MaxInputLength"/> before it is tokenized.
        /// </summary>
        /// <param name="input">The input WQL string.</param>
        /// <exception cref="WqlParseException">The statement is too long.</exception>
        private void EnsureWithinLength(string input)
        {
            if (input != null && input.Length > MaxInputLength)
            {
                throw new WqlParseException("webexpress.webindex:wql.too_long", []);
            }
        }

        /// <summary>
        /// Refuses a statement whose nesting or number of logical operators exceeds the limits.
        /// </summary>
        /// <remarks>
        /// The check runs over the flat token list, before the recursive descent starts, so a
        /// statement built to exhaust the stack never reaches a recursive call. The content of a
        /// quoted value is no syntax and is skipped.
        /// </remarks>
        /// <param name="tokens">The tokens of the statement.</param>
        /// <exception cref="WqlParseException">A limit is exceeded.</exception>
        private void EnsureWithinLimits(IEnumerable<WqlToken> tokens)
        {
            var depth = 0;
            var operators = 0;

            foreach (var token in tokens)
            {
                if (token.IsQuotedContent)
                {
                    continue;
                }

                switch (token.Value)
                {
                    case "(":
                        if (++depth > MaxNestingDepth)
                        {
                            throw new WqlParseException("webexpress.webindex:wql.too_deep", token);
                        }
                        break;
                    case ")":
                        // an unbalanced closing parenthesis is a syntax error the parser reports
                        depth = Math.Max(0, depth - 1);
                        break;
                    case "&":
                    case "||":
                        operators++;
                        break;
                    default:
                        if (string.Equals(token.Value, "and", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(token.Value, "or", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(token.Value, "not", StringComparison.OrdinalIgnoreCase))
                        {
                            operators++;
                        }
                        break;
                }

                if (operators > MaxLogicalOperators)
                {
                    throw new WqlParseException("webexpress.webindex:wql.too_complex", token);
                }
            }
        }

        /// <summary>
        /// Tokenizes the input string into a queue of WQL tokens.
        /// </summary>
        /// <param name="input">The input string.</param>
        /// <returns>The token queue.</returns>
        private static Queue<WqlToken> Tokenize(string input)
        {
            var tokens = new Queue<WqlToken>();

            if (string.IsNullOrEmpty(input))
            {
                return tokens;
            }

            var currentToken = new WqlToken();

            for (int i = 0; i < input.Length; i++)
            {
                var c = input[i];

                if (char.IsWhiteSpace(c))
                {
                    if (!currentToken.IsEmpty)
                    {
                        tokens.Enqueue(currentToken);

                        // collapse consecutive spaces
                        while (i < input.Length - 1 && input[i + 1] == ' ')
                        {
                            i++;
                        }
                    }

                    currentToken = new WqlToken() { Offset = i + 1 };
                }
                else if (c == ',' || c == '(' || c == ')')
                {
                    if (!currentToken.IsEmpty)
                    {
                        tokens.Enqueue(currentToken);
                    }

                    tokens.Enqueue(new WqlToken() { Value = c.ToString(), Offset = i });
                    currentToken = new WqlToken() { Offset = i + 1 };
                }
                else if (c == '=' || c == '~' || c == '<' || c == '>' || c == '!' || c == '%' || c == ':' || c == '|' || c == '&')
                {
                    if (!currentToken.IsEmpty)
                    {
                        var lastCharacter = currentToken.LastCharacter;

                        if (!(lastCharacter == '=' ||
                              lastCharacter == '~' ||
                              lastCharacter == '<' ||
                              lastCharacter == '>' ||
                              lastCharacter == '!' ||
                              lastCharacter == '%' ||
                              lastCharacter == ':' ||
                              lastCharacter == '|' ||
                              lastCharacter == '&'))
                        {
                            tokens.Enqueue(currentToken);
                            currentToken = new WqlToken() { Offset = i };
                        }
                    }

                    currentToken.Append(c);
                }
                else if (c == '"' || c == '\'')
                {
                    var startChar = c;

                    if (!currentToken.IsEmpty)
                    {
                        tokens.Enqueue(currentToken);
                    }

                    // opening quote token, anchored at the quote character
                    currentToken = new WqlToken() { Offset = i };
                    currentToken.Append(c);
                    tokens.Enqueue(currentToken);

                    i++;
                    currentToken = new WqlToken() { Offset = i, IsQuotedContent = true };

                    // read content until closing quote; a doubled quote stands for the quote
                    // itself, as in 'O''Brien'
                    while (i < input.Length && (input[i] != startChar || i + 1 < input.Length && input[i + 1] == startChar))
                    {
                        var span = input[i] == startChar ? 2 : 1;

                        currentToken.Append(input[i], span);
                        i += span;
                    }

                    if (i < input.Length)
                    {
                        tokens.Enqueue(currentToken);

                        // closing quote token, anchored at the closing quote character
                        currentToken = new WqlToken() { Offset = i };
                        currentToken.Append(input[i]);
                        tokens.Enqueue(currentToken);
                        currentToken = new WqlToken() { Offset = i + 1 };
                    }
                    else
                    {
                        // unterminated string - enqueue whatever was collected so parsing
                        // can still produce a meaningful error message
                        if (!currentToken.IsEmpty)
                        {
                            tokens.Enqueue(currentToken);
                        }

                        currentToken = new WqlToken() { Offset = i };
                    }
                }
                else
                {
                    var lastCharacter = currentToken.LastCharacter;

                    if (lastCharacter == '=' ||
                        lastCharacter == '~' ||
                        lastCharacter == '<' ||
                        lastCharacter == '>' ||
                        lastCharacter == '!' ||
                        lastCharacter == '%' ||
                        lastCharacter == ':' ||
                        lastCharacter == '|' ||
                        lastCharacter == '&')
                    {
                        tokens.Enqueue(currentToken);
                        currentToken = new WqlToken() { Offset = i };
                    }

                    currentToken.Append(c);
                }
            }

            if (!currentToken.IsEmpty)
            {
                tokens.Enqueue(currentToken);
            }

            return tokens;
        }

        /// <summary>
        /// Peeks whether the next tokens form a function call - a name followed by an opening
        /// parenthesis - which may stand on the left-hand side of a condition.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>True if a function call follows, otherwise false.</returns>
        private static bool PeekFunctionCall(Queue<WqlToken> tokenQueue)
        {
            return tokenQueue.Count > 1 &&
                NameRegex().IsMatch(tokenQueue.Peek().Value ?? "") &&
                tokenQueue.ElementAt(1).Value == "(";
        }

        /// <summary>
        /// Peeks whether the next token matches the given literal (case-insensitive).
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="currentToken">The literal to check.</param>
        /// <returns>True if matched; otherwise false.</returns>
        private static bool PeekToken(Queue<WqlToken> tokenQueue, string currentToken)
        {
            return tokenQueue.Count > 0 && string.Equals(tokenQueue.Peek().Value, currentToken, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Peeks whether the next tokens match the given sequence of literals (order-sensitive, case-insensitive).
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="tokens">The literal sequence to check.</param>
        /// <returns>True if the sequence matches; otherwise false.</returns>
        private static bool PeekToken(Queue<WqlToken> tokenQueue, params string[] tokens)
        {
            if (tokenQueue.Count < tokens.Length)
            {
                return false;
            }

            for (int i = 0; i < tokens.Length; i++)
            {
                if (!string.Equals(tokenQueue.ElementAt(i).Value, tokens[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Peeks whether the next token matches the given regex.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="regex">The regular expression.</param>
        /// <returns>True if matched; otherwise false.</returns>
        private static bool PeekToken(Queue<WqlToken> tokenQueue, Regex regex)
        {
            return tokenQueue.Count > 0 && regex.IsMatch(tokenQueue.Peek().Value?.ToLowerInvariant() ?? "");
        }

        /// <summary>
        /// Returns the next token without consuming it.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The next token or null.</returns>
        private static WqlToken PeekToken(Queue<WqlToken> tokenQueue)
        {
            return tokenQueue.Count != 0 ? tokenQueue.Peek() : null;
        }

        /// <summary>
        /// Reads the current token.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <returns>The token read or null.</returns>
        private static WqlToken ReadToken(Queue<WqlToken> tokenQueue)
        {
            return tokenQueue.Count != 0 ? tokenQueue.Dequeue() : null;
        }

        /// <summary>
        /// Reads and validates the current token against a literal.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="token">The expected literal.</param>
        /// <returns>The token read.</returns>
        private static WqlToken ReadToken(Queue<WqlToken> tokenQueue, string token)
        {
            if (PeekToken(tokenQueue, token))
            {
                return tokenQueue.Dequeue();
            }

            throw new WqlParseException
            (
                "webexpress.webindex:wql.expected_token",
                PeekToken(tokenQueue)
            );
        }

        /// <summary>
        /// Reads and validates a sequence of literal tokens in order.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="tokens">The expected sequence.</param>
        /// <returns>The tokens read.</returns>
        private static IEnumerable<WqlToken> ReadToken(Queue<WqlToken> tokenQueue, params string[] tokens)
        {
            foreach (var token in tokens)
            {
                if (PeekToken(tokenQueue, token))
                {
                    yield return tokenQueue.Dequeue();
                }
                else
                {
                    throw new WqlParseException
                    (
                        "webexpress.webindex:wql.expected_token",
                        PeekToken(tokenQueue)
                    );
                }
            }
        }

        /// <summary>
        /// Reads and validates the current token against a regex.
        /// </summary>
        /// <param name="tokenQueue">The token queue.</param>
        /// <param name="regex">The regular expression.</param>
        /// <returns>The token read.</returns>
        private static WqlToken ReadToken(Queue<WqlToken> tokenQueue, Regex regex)
        {
            if (PeekToken(tokenQueue, regex))
            {
                return tokenQueue.Dequeue();
            }

            throw new WqlParseException
            (
                "webexpress.webindex:wql.expected_token_matching",
                PeekToken(tokenQueue)
            );
        }

        /// <summary>
        /// Registers a condition type by its operator token.
        /// </summary>
        /// <typeparam name="TCondition">The condition type.</typeparam>
        public void RegisterCondition<TCondition>()
            where TCondition : IWqlExpressionNodeFilterCondition<TIndexItem>, new()
        {
            var op = new TCondition().Operator;

            if (!Conditions.ContainsKey(op))
            {
                Conditions.Add(op, typeof(TCondition));
                return;
            }

            throw new Exception($"Condition '{op}' cannot be registered because it already exists.");
        }

        /// <summary>
        /// Registers a function type by its name token.
        /// </summary>
        /// <typeparam name="TFunction">The function type.</typeparam>
        public void RegisterFunction<TFunction>()
            where TFunction : IWqlExpressionNodeFilterFunction, new()
        {
            var name = new TFunction().Name?.ToLowerInvariant();

            if (name is not null && Predicates.ContainsKey(name))
            {
                throw new Exception($"Function '{name}' cannot be registered because a predicate of that name exists.");
            }

            if (!Functions.ContainsKey(name))
            {
                Functions.Add(name, typeof(TFunction));
                return;
            }

            throw new Exception($"Function '{name}' cannot be registered because it already exists.");
        }

        /// <summary>
        /// Removes a registered condition by operator.
        /// </summary>
        /// <param name="op">The operator.</param>
        public void RemoveCondition(string op)
        {
            Conditions.Remove(op);
        }

        /// <summary>
        /// Registers a predicate: a function that stands for a whole condition and may bind
        /// state computed ahead. A predicate of a name that is taken replaces the old one, so a
        /// predicate whose state changed is registered again. The name of a scalar function is
        /// not available, since a predicate would hide it from every condition.
        /// </summary>
        /// <param name="predicate">The predicate.</param>
        /// <exception cref="ArgumentException">The name cannot be called, or a scalar function carries it.</exception>
        public void RegisterPredicate(IWqlPredicate<TIndexItem> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentException.ThrowIfNullOrWhiteSpace(predicate.Name);

            if (!NameRegex().IsMatch(predicate.Name))
            {
                throw new ArgumentException($"The predicate name '{predicate.Name}' is not a name a statement can call.", nameof(predicate));
            }

            if (Functions.ContainsKey(predicate.Name.ToLowerInvariant()))
            {
                throw new ArgumentException($"The predicate '{predicate.Name}' cannot be registered because a function of that name exists.", nameof(predicate));
            }

            Predicates[predicate.Name] = predicate;
        }

        /// <summary>
        /// Registers an attribute a statement may name besides the properties of the item. An
        /// attribute of a name that is taken replaces the old one; a property of the item of
        /// the same name takes precedence over it.
        /// </summary>
        /// <param name="attribute">The attribute.</param>
        /// <exception cref="ArgumentException">The name is no single word, or the attribute has no type.</exception>
        public void RegisterAttribute(IWqlAttribute<TIndexItem> attribute)
        {
            ArgumentNullException.ThrowIfNull(attribute);
            ArgumentException.ThrowIfNullOrWhiteSpace(attribute.Name);

            if (!AttributeNameRegex().IsMatch(attribute.Name))
            {
                throw new ArgumentException($"The attribute name '{attribute.Name}' is not a name a statement can write.", nameof(attribute));
            }

            if (attribute.Type is null)
            {
                throw new ArgumentException($"The attribute '{attribute.Name}' has no type.", nameof(attribute));
            }

            CustomAttributes[attribute.Name] = attribute;
        }

        /// <summary>
        /// Returns the registered attribute a name denotes: an attribute registered under the
        /// name, or the attribute a path answers that begins with a registered
        /// <see cref="IWqlPathAttribute{TIndexItem}"/> (<c>Manufacturer.Description</c>). A
        /// property of the item is not looked for; it takes precedence where the parser reads
        /// a statement.
        /// </summary>
        /// <param name="name">The name as a statement writes it, in any casing.</param>
        /// <returns>The attribute, or null when the name denotes none.</returns>
        public IWqlAttribute<TIndexItem> FindAttribute(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (CustomAttributes.TryGetValue(name, out var registered))
            {
                return registered;
            }

            var dot = name.IndexOf('.');

            if (dot <= 0 || dot == name.Length - 1 || !name.Split('.').All(x => AttributeNameRegex().IsMatch(x)))
            {
                return null;
            }

            return CustomAttributes.TryGetValue(name[..dot], out var head) && head is IWqlPathAttribute<TIndexItem> path
                ? Valid(path.Member(name[(dot + 1)..]))
                : null;
        }

        /// <summary>
        /// Returns an attribute a path answered if a statement can use it.
        /// </summary>
        /// <param name="attribute">The attribute, or null.</param>
        /// <returns>The attribute, or null when it has no name or no type.</returns>
        private static IWqlAttribute<TIndexItem> Valid(IWqlAttribute<TIndexItem> attribute)
        {
            return attribute is not null && !string.IsNullOrWhiteSpace(attribute.Name) && attribute.Type is not null
                ? attribute
                : null;
        }

        /// <summary>
        /// Removes a registered attribute by name.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        public void RemoveAttribute(string name)
        {
            CustomAttributes.Remove(name ?? "");
        }

        /// <summary>
        /// Removes a registered predicate by name.
        /// </summary>
        /// <param name="name">The predicate name.</param>
        public void RemovePredicate(string name)
        {
            Predicates.Remove(name ?? "");
        }

        /// <summary>
        /// Removes a registered function by name.
        /// </summary>
        /// <param name="name">The function name.</param>
        public void RemoveFunction(string name)
        {
            Functions.Remove(name);
        }

        /// <summary>
        /// Recursively extracts field metadata from a type for attribute lookup.
        /// </summary>
        /// <param name="type">The type to inspect.</param>
        /// <param name="prefix">The parent prefix for nested properties.</param>
        /// <param name="processedTypes">A set to prevent cycles.</param>
        /// <returns>An enumeration of field metadata.</returns>
        private static IEnumerable<IndexFieldData> GetFieldData(Type type, string prefix = "", HashSet<Type> processedTypes = null)
        {
            processedTypes ??= [];

            if (processedTypes.Contains(type))
            {
                yield break;
            }

            processedTypes.Add(type);

            foreach (var property in type.GetProperties())
            {
                string propertyName = string.IsNullOrEmpty(prefix) ? property.Name : $"{prefix}.{property.Name}";

                yield return new IndexFieldData
                {
                    Name = propertyName,
                    Type = property.PropertyType,
                    PropertyInfo = property
                };

                if (property.PropertyType.IsClass && property.PropertyType != typeof(string))
                {
                    foreach (var subProperty in GetFieldData(property.PropertyType, propertyName, processedTypes))
                    {
                        yield return subProperty;
                    }
                }
            }

            // path-based cycle detection: release the type so sibling properties
            // of the same type still contribute their nested fields
            processedTypes.Remove(type);
        }
    }
}
