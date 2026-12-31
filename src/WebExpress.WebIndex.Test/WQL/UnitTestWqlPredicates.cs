using WebExpress.WebIndex.Test.Document;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Function;
using WebExpress.WebIndex.Wql.Predicate;
using Xunit;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests the predicate functions of WQL: a function that stands for a whole condition and
    /// binds state computed ahead, here a set of ids by name.
    /// </summary>
    /// <param name="fixture">The index with the test documents.</param>
    public class UnitTestWqlPredicates(UnitTestIndexFixtureWqlA fixture) : IClassFixture<UnitTestIndexFixtureWqlA>
    {
        private static readonly Guid HelenaA = new("b2e8a5c3-1f6d-4e7b-9e1f-8c1a9d0f2b4a");
        private static readonly Guid HelenaB = new("c7d8f9e0-3a2b-4c5d-8e6f-9a1b0c2d4e5f");
        private static readonly Guid Bob = new("0d740124-7707-4b1a-a9f1-3a365a15f60b");

        /// <summary>
        /// The id sets the predicate knows.
        /// </summary>
        private static readonly Dictionary<string, Guid[]> Groups = new()
        {
            ["SD-12"] = [HelenaA, HelenaB, Bob],
            ["SD-13"] = []
        };

        /// <summary>
        /// Returns the test context.
        /// </summary>
        protected UnitTestIndexFixtureWqlA Fixture { get; } = fixture;

        /// <summary>
        /// Builds a parser that knows within(&lt;group&gt;).
        /// </summary>
        /// <returns>The parser.</returns>
        private static WqlParser<UnitTestIndexTestDocumentA> Parser()
        {
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("within", arguments =>
            {
                // the set is computed when the statement is bound, not once per item
                var ids = Groups[(string)arguments[0]].ToList();

                return x => ids.Contains(x.Id);
            }));

            return parser;
        }

        /// <summary>
        /// Tests that a predicate filters by its bound set, in memory and against the index alike.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="count">The expected number of matches.</param>
        [Theory]
        [InlineData("within('SD-12')", 3)]
        [InlineData("WITHIN(\"SD-12\")", 3)]
        [InlineData("within('SD-13')", 0)]
        [InlineData("within('SD-12') and text ~ 'Bob'", 1)]
        [InlineData("text ~ 'Bob' or within('SD-12')", 8)]
        [InlineData("not within('SD-12')", 8)]
        [InlineData("(within('SD-12'))", 3)]
        public void Filter(string wql, int count)
        {
            // arrange
            var statement = Parser().Parse(wql);
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>();

            // act
            var inMemory = statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).ToList();
            var translatable = statement.ToQuery(WqlQueryMode.Translatable).Apply(Fixture.TestData.AsQueryable()).ToList();
            var indexed = statement.Apply(document).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(count, inMemory.Count);
            Assert.Equal(count, translatable.Count);
            Assert.Equal(inMemory.Select(x => x.Id).OrderBy(x => x), indexed.Select(x => x.Id).OrderBy(x => x));
        }

        /// <summary>
        /// Tests that a call the predicate cannot bind, or one with an attribute as argument, is an error.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("within('SD-99')")]
        [InlineData("within(text)")]
        [InlineData("within('SD-12'")]
        public void Refused(string wql)
        {
            // act
            var statement = Parser().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
        }

        /// <summary>
        /// Tests that a parser without the predicate does not know the call, and that a removed
        /// predicate is unknown again.
        /// </summary>
        [Fact]
        public void Unregistered()
        {
            // arrange
            var parser = Parser();
            parser.RemovePredicate("within");

            // act
            var statement = parser.Parse("within('SD-12')");

            // validation
            Assert.True(statement.HasErrors);
            Assert.True(new WqlParser<UnitTestIndexTestDocumentA>().Parse("within('SD-12')").HasErrors);
        }

        /// <summary>
        /// Tests that a predicate registered in the index manager is known to the statements the
        /// manager reads as text, and unknown again once it is removed.
        /// </summary>
        [Fact]
        public void IndexManagerKnowsRegisteredPredicates()
        {
            // arrange
            var ids = Groups["SD-12"].ToList();
            Fixture.IndexManager.RegisterWqlPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("within", _ => x => ids.Contains(x.Id)));

            // act
            var registered = Fixture.IndexManager.Retrieve<UnitTestIndexTestDocumentA>("within('SD-12')").ToList();
            Fixture.IndexManager.RemoveWqlPredicate<UnitTestIndexTestDocumentA>("within");
            var removed = Fixture.IndexManager.Retrieve<UnitTestIndexTestDocumentA>("within('SD-12')").ToList();

            // validation
            Assert.Equal(3, registered.Count);
            Assert.Empty(removed);
        }

        /// <summary>
        /// Tests that the statement prints the call as written - a function argument as the call
        /// and not its result - in a form the parser reads back to the same text.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="call">The call as the statement prints it.</param>
        [Theory]
        [InlineData("within('SD-12') and text ~ 'Bob'", "within('SD-12')")]
        [InlineData("echo(\"O'Brien\")", "echo('O''Brien')")]
        [InlineData("echo('a\"b', 12, true, null)", "echo('a\"b', 12, true, null)")]
        [InlineData("echo(now())", "echo(now())")]
        public void Text(string wql, string call)
        {
            // arrange
            var parser = Parser();
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("echo", _ => x => true));

            // act
            var statement = parser.Parse(wql);
            var reparsed = parser.Parse(statement.Filter.ToString());

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.False(reparsed.HasErrors, reparsed.Error?.Message);
            Assert.Contains(call, statement.Filter.ToString());
            Assert.Equal(statement.Filter.ToString(), reparsed.Filter.ToString());
        }

        /// <summary>
        /// Tests that a number reaches the predicate exactly as written: a whole number as a long,
        /// which a double would round beyond 2^53, and any other as a decimal.
        /// </summary>
        [Fact]
        public void NumbersArriveExactly()
        {
            // arrange
            IReadOnlyList<object> received = null;
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("sprint", arguments =>
            {
                received = arguments;

                return x => true;
            }));

            // act
            var statement = parser.Parse("sprint(9007199254740993, 12, 1.25)");

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(9007199254740993L, received[0]);
            Assert.Equal(12, Convert.ToInt32(received[1]));
            Assert.Equal(1.25m, received[2]);
        }

        /// <summary>
        /// Tests that a predicate failing for a reason other than its arguments - here a timeout
        /// of a lookup - is passed on to the caller instead of turning into an empty result.
        /// </summary>
        [Fact]
        public void FailureOfThePredicateIsPassedOn()
        {
            // arrange
            var predicate = new WqlPredicate<UnitTestIndexTestDocumentA>("lookup", _ => throw new TimeoutException());
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterPredicate(predicate);
            Fixture.IndexManager.RegisterWqlPredicate(predicate);

            try
            {
                // act
                var parsed = Assert.Throws<WqlPredicateException>(() => parser.Parse("lookup('SD-12')"));
                var retrieved = Assert.Throws<WqlPredicateException>(() => Fixture.IndexManager.Retrieve<UnitTestIndexTestDocumentA>("lookup('SD-12')").ToList());

                // validation
                Assert.IsType<TimeoutException>(parsed.InnerException);
                Assert.Equal("lookup", parsed.Predicate);
                Assert.IsType<TimeoutException>(retrieved.InnerException);
            }
            finally
            {
                Fixture.IndexManager.RemoveWqlPredicate<UnitTestIndexTestDocumentA>("lookup");
            }
        }

        /// <summary>
        /// Tests that a call that does not fit what the predicate reads from it - a missing
        /// argument, one of another type - is an error of the statement.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("within()")]
        [InlineData("within(12)")]
        public void ArgumentFaultIsAnError(string wql)
        {
            // act
            var statement = Parser().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.predicate_failed", statement.Error.Message);
        }

        /// <summary>
        /// Tests that an unclosed call reports the missing parenthesis.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("within('SD-12'")]
        [InlineData("within('SD-12' 'SD-13')")]
        [InlineData("len(text")]
        public void UnclosedCall(string wql)
        {
            // act
            var statement = Parser().Parse(wql);

            // validation
            Assert.Equal("webexpress.webindex:wql.expected_close_parenthesis", statement.Error?.Message);
        }

        /// <summary>
        /// Tests that a predicate cannot take the name of a scalar function, which it would hide
        /// from every condition, nor a name no statement can call - neither on the parser nor
        /// in the index manager - and that a function cannot take the name of a predicate.
        /// </summary>
        [Fact]
        public void NamesAreChecked()
        {
            // arrange
            var parser = Parser();
            parser.RemoveFunction("len");
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("len", _ => x => true));

            // validation
            Assert.Throws<ArgumentException>(() => Parser().RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("len", _ => x => true)));
            Assert.Throws<ArgumentException>(() => Parser().RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("in-sprint", _ => x => true)));
            Assert.Throws<ArgumentException>(() => Fixture.IndexManager.RegisterWqlPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("upper", _ => x => true)));
            Assert.ThrowsAny<Exception>(() => parser.RegisterFunction<WqlExpressionNodeFilterFunctionLen<UnitTestIndexTestDocumentA>>());
            Assert.False(Parser().Parse("len(text) > 3").HasErrors);
        }

        /// <summary>
        /// Tests that a predicate over a set of ids filters like one over an expression, in memory
        /// and against the index alike, and that an id no item carries matches nothing.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="count">The expected number of matches.</param>
        [Theory]
        [InlineData("within('SD-12')", 3)]
        [InlineData("within('SD-13')", 0)]
        [InlineData("within('SD-12') and text ~ 'Bob'", 1)]
        [InlineData("not within('SD-12')", 8)]
        public void IdPredicate(string wql, int count)
        {
            // arrange
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterPredicate(new WqlIdPredicate<UnitTestIndexTestDocumentA>("within", arguments => [.. Groups[(string)arguments[0]], Guid.NewGuid()]));
            var statement = parser.Parse(wql);
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>();

            // act
            var inMemory = statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).ToList();
            var translatable = statement.ToQuery(WqlQueryMode.Translatable).Apply(Fixture.TestData.AsQueryable()).ToList();
            var indexed = statement.Apply(document).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(count, inMemory.Count);
            Assert.Equal(count, translatable.Count);
            Assert.Equal(inMemory.Select(x => x.Id).OrderBy(x => x), indexed.Select(x => x.Id).OrderBy(x => x));
        }

        /// <summary>
        /// Tests that the lookahead offers a predicate where a condition may start, and that a
        /// parser without predicates prompts as before.
        /// </summary>
        /// <param name="wql">The statement typed so far.</param>
        [Theory]
        [InlineData("")]
        [InlineData("not")]
        [InlineData("(")]
        [InlineData("text ~ 'Bob' and")]
        public void LookaheadOffersPredicates(string wql)
        {
            // act
            var with = Parser().Analyze(wql);
            var without = new WqlParser<UnitTestIndexTestDocumentA>().Analyze(wql);

            // validation
            Assert.Contains(WqlExpressionType.Predicate, with.ExpectedNextTokens);
            Assert.DoesNotContain(WqlExpressionType.Function, with.ExpectedNextTokens);
            Assert.DoesNotContain(WqlExpressionType.Predicate, without.ExpectedNextTokens);
            Assert.Equal(["within"], Parser().PredicateNames);
        }

        /// <summary>
        /// Tests that a predicate call is told from a scalar function call by its token type, so a
        /// prompt offers each only where it may stand: a predicate where a condition starts, a
        /// function where a value does, and neither among the constant arguments of a predicate.
        /// </summary>
        /// <param name="wql">The statement typed so far.</param>
        /// <param name="type">The type of the last call name.</param>
        /// <param name="expected">The token types expected after the statement.</param>
        [Theory]
        [InlineData("within('SD-12', ", WqlExpressionType.Predicate, new[] { WqlExpressionType.Parameter })]
        [InlineData("text ~ concat(text, ", WqlExpressionType.Function, new[] { WqlExpressionType.Parameter, WqlExpressionType.Function })]
        [InlineData("text ~ 'Bob' order by", null, new[] { WqlExpressionType.Attribute })]
        public void LookaheadTellsPredicatesFromFunctions(string wql, WqlExpressionType? type, WqlExpressionType[] expected)
        {
            // act
            var lookahead = Parser().Analyze(wql);
            var call = lookahead.Items.LastOrDefault(x => x.ExpressionType is WqlExpressionType.Predicate or WqlExpressionType.Function);

            // validation
            Assert.Equal(type, call?.ExpressionType);
            Assert.Equal(expected, lookahead.ExpectedNextTokens);
            Assert.Contains("now", Parser().FunctionNames);
            Assert.DoesNotContain("within", Parser().FunctionNames);
        }

        /// <summary>
        /// Builds a parser that also knows matching(&lt;condition or name&gt;, &lt;suffix&gt;): the
        /// items a condition holds for, or those of a group by its name.
        /// </summary>
        /// <param name="received">Receives the arguments of every binding.</param>
        /// <returns>The parser.</returns>
        private WqlParser<UnitTestIndexTestDocumentA> SubqueryParser(List<IReadOnlyList<object>> received = null)
        {
            var parser = Parser();
            parser.RegisterPredicate(new WqlIdPredicate<UnitTestIndexTestDocumentA>("matching", arguments =>
            {
                received?.Add(arguments);

                return arguments[0] is WqlSubquery<UnitTestIndexTestDocumentA> subquery
                    ? subquery.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id)
                    : Groups[(string)arguments[0]];
            }, index => index == 0));

            return parser;
        }

        /// <summary>
        /// Tests that a predicate that accepts a condition as argument receives it, alone, nested
        /// or beside constants, and that the value forms at the same position stay values.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="same">A statement without the predicate that selects the same items.</param>
        [Theory]
        [InlineData("matching(text ~ 'Bob')", "text ~ 'Bob'")]
        [InlineData("matching(text ~ 'Bob', 'x')", "text ~ 'Bob'")]
        [InlineData("not matching(text ~ 'Bob')", "not text ~ 'Bob'")]
        [InlineData("matching(not text ~ 'Bob')", "not text ~ 'Bob'")]
        [InlineData("matching((text ~ 'Bob' or text ~ 'Helena') and text ~ 'Helena', 'x')", "(text ~ 'Bob' or text ~ 'Helena') and text ~ 'Helena'")]
        [InlineData("matching(len(text) > 3)", "len(text) > 3")]
        [InlineData("matching(text in ('a', 'b'), 'x')", "text in ('a', 'b')")]
        [InlineData("matching(matching(text ~ 'Bob'))", "text ~ 'Bob'")]
        [InlineData("matching(within('SD-12') and text ~ 'Bob') or within('SD-13')", "within('SD-12') and text ~ 'Bob'")]
        [InlineData("matching('SD-12')", "within('SD-12')")]
        [InlineData("matching(concat('SD', '-12'))", "within('SD-12')")]
        public void Subquery(string wql, string same)
        {
            // arrange
            var parser = SubqueryParser();
            var statement = parser.Parse(wql);
            var reparsed = parser.Parse(statement.Filter?.ToString());
            var expected = parser.Parse(same).ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id).Order().ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.False(reparsed.HasErrors, reparsed.Error?.Message);
            Assert.Equal(statement.Filter.ToString(), reparsed.Filter.ToString());
            Assert.Equal(expected, statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id).Order());
            Assert.Equal(expected, statement.ToQuery(WqlQueryMode.Translatable).Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id).Order());
            Assert.Equal(expected, statement.Apply(Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>()).Select(x => x.Id).Order());
        }

        /// <summary>
        /// Tests that a faulty condition within a call refuses the statement without asking the
        /// predicate, and that a predicate that takes constants only takes no condition.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("matching(missing = 1)")]
        [InlineData("matching(text ~ )")]
        [InlineData("matching(text = ,)")]
        [InlineData("matching(text = , , 'blocks')")]
        [InlineData("matching(text = , and text ~ 'Bob')")]
        [InlineData("matching(,)")]
        [InlineData("matching('SD-12', ,)")]
        [InlineData("matching(len(text))")]
        [InlineData("matching(text ~ 'Bob'")]
        [InlineData("matching(text)")]
        [InlineData("matching('SD-12', text ~ 'Bob')")]
        [InlineData("within(text ~ 'Bob')")]
        public void SubqueryRefused(string wql)
        {
            // arrange
            var received = new List<IReadOnlyList<object>>();

            // act
            var statement = SubqueryParser(received).Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Empty(received);
        }

        /// <summary>
        /// Tests that a separator does not stand for a missing value, in any kind of condition,
        /// while a quoted comma is a value.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="message">The message key, or null for a valid statement.</param>
        [Theory]
        [InlineData("text = ,", "webexpress.webindex:wql.expected_value")]
        [InlineData("text in (,)", "webexpress.webindex:wql.expected_value")]
        [InlineData("text in ('a', , 'b')", "webexpress.webindex:wql.expected_value")]
        [InlineData("text ~ concat(, 'a')", "webexpress.webindex:wql.expected_value")]
        [InlineData("matching(text = ,)", "webexpress.webindex:wql.expected_value")]
        [InlineData("text = ','", null)]
        [InlineData("text in (',', ',')", null)]
        [InlineData("matching(text = ',')", null)]
        public void SeparatorIsNoValue(string wql, string message)
        {
            // act
            var statement = SubqueryParser().Parse(wql);

            // validation
            Assert.Equal(message, statement.Error?.Message);
        }

        /// <summary>
        /// Tests that the analysis of a statement being typed binds no predicate, not even one
        /// that would fail.
        /// </summary>
        /// <param name="wql">The statement typed so far.</param>
        [Theory]
        [InlineData("matching('SD-99')")]
        [InlineData("matching(text ~ 'Bob') and matching('SD-12')")]
        [InlineData("matching(matching('SD-12'))")]
        public void AnalysisBindsNothing(string wql)
        {
            // arrange
            var received = new List<IReadOnlyList<object>>();

            // act
            var lookahead = SubqueryParser(received).Analyze(wql);

            // validation
            Assert.True(lookahead.IsValidSoFar);
            Assert.Empty(received);
        }

        /// <summary>
        /// Tests that the lookahead offers the start of a condition where a predicate accepts
        /// one, and the next argument behind it.
        /// </summary>
        /// <param name="wql">The statement typed so far.</param>
        /// <param name="expected">A token type that may follow.</param>
        /// <param name="offered">Whether it is offered.</param>
        [Theory]
        [InlineData("matching(", WqlExpressionType.Attribute, true)]
        [InlineData("matching(", WqlExpressionType.Predicate, true)]
        [InlineData("matching(", WqlExpressionType.Parameter, true)]
        [InlineData("matching(te", WqlExpressionType.Operator, true)]
        [InlineData("matching(text ~ 'Bob'", WqlExpressionType.Separator, true)]
        [InlineData("matching(text ~ 'Bob'", WqlExpressionType.LogicalOperator, true)]
        [InlineData("matching(text ~ 'Bob', ", WqlExpressionType.Attribute, false)]
        [InlineData("matching(len(text) ", WqlExpressionType.Operator, true)]
        [InlineData("matching(len(text) ", WqlExpressionType.Separator, false)]
        [InlineData("matching(concat('SD', '-12') ", WqlExpressionType.Operator, true)]
        [InlineData("matching(concat('SD', '-12') ", WqlExpressionType.Separator, true)]
        [InlineData("matching('SD-12', concat('a', 'b') ", WqlExpressionType.Operator, false)]
        [InlineData("within(concat('SD', '-12') ", WqlExpressionType.Operator, false)]
        [InlineData("within(", WqlExpressionType.Attribute, false)]
        public void LookaheadOffersSubquery(string wql, WqlExpressionType expected, bool offered)
        {
            // act
            var lookahead = SubqueryParser().Analyze(wql);

            // validation
            Assert.Equal(offered, lookahead.ExpectedNextTokens.Contains(expected));
        }

        /// <summary>
        /// Tests that a predicate that says why it refuses its arguments gives the statement
        /// its message and the values of it, located at the call.
        /// </summary>
        [Fact]
        public void OwnMessage()
        {
            // arrange
            var parser = Parser();
            parser.RegisterPredicate(new WqlIdPredicate<UnitTestIndexTestDocumentA>("linked", arguments =>
                throw new WqlPredicateArgumentException("app:link.unknown", arguments[0])));

            // act
            var statement = parser.Parse("text ~ 'Bob' and linked('blokcs')");

            // validation
            Assert.Equal("app:link.unknown", statement.Error?.Message);
            Assert.Equal(["blokcs"], statement.Error.Arguments);
            Assert.Equal(17, statement.Error.Position);
        }
    }
}
