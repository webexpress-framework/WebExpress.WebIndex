using WebExpress.WebIndex.Test.Document;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Condition;
using WebExpress.WebIndex.Wql.Predicate;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests the short form of the text predicate: <c>~ 'server'</c> without an attribute, which
    /// calls the predicate the application names.
    /// </summary>
    /// <param name="fixture">The index with the test documents.</param>
    public class UnitTestWqlTextForm(UnitTestIndexFixtureWqlA fixture) : IClassFixture<UnitTestIndexFixtureWqlA>
    {
        /// <summary>
        /// Returns the test context.
        /// </summary>
        protected UnitTestIndexFixtureWqlA Fixture { get; } = fixture;

        /// <summary>
        /// Builds a parser whose short form calls find(&lt;text&gt;), a search in the text of an item.
        /// </summary>
        /// <param name="calls">Collects the arguments of every bound call.</param>
        /// <returns>The parser.</returns>
        private static WqlParser<UnitTestIndexTestDocumentA> Parser(List<object> calls = null)
        {
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterPredicate(Find(calls));
            parser.TextPredicate = "find";

            return parser;
        }

        /// <summary>
        /// Creates the predicate the short form calls.
        /// </summary>
        /// <param name="calls">Collects the arguments of every bound call.</param>
        /// <returns>The predicate.</returns>
        private static WqlTextPredicate<UnitTestIndexTestDocumentA> Find(List<object> calls = null)
        {
            return new WqlTextPredicate<UnitTestIndexTestDocumentA>("find", arguments =>
            {
                calls?.AddRange(arguments);

                if (arguments.Count != 1 || string.IsNullOrWhiteSpace(arguments[0] as string))
                {
                    throw new WqlPredicateArgumentException("test:find.empty", arguments.Count);
                }

                var text = ((string)arguments[0]).ToLowerInvariant();

                return new WqlTextHits<UnitTestIndexTestDocumentA>(x => x.Text.ToLower().Contains(text), null);
            });
        }

        /// <summary>
        /// Tests that the short form finds what the call finds, alone and joined with other
        /// conditions, in memory, translated and against the index alike.
        /// </summary>
        /// <param name="shortForm">The statement in the short form.</param>
        /// <param name="call">The statement that calls the predicate.</param>
        [Theory]
        [InlineData("~ 'Helena'", "find('Helena')")]
        [InlineData("~'Helena'", "find('Helena')")]
        [InlineData("~ \"Helena\"", "find(\"Helena\")")]
        [InlineData("~ Helena", "find(Helena)")]
        [InlineData("not ~ 'Helena'", "not find('Helena')")]
        [InlineData("~ 'Helena' and Text ~ 'Hello'", "find('Helena') and Text ~ 'Hello'")]
        [InlineData("not Text ~ 'Bob' and ~ 'Helena'", "not Text ~ 'Bob' and find('Helena')")]
        [InlineData("Text ~ 'Bob' or ~ 'Helena'", "Text ~ 'Bob' or find('Helena')")]
        [InlineData("(~ 'Helena' or ~ 'Bob') and not ~ 'hello'", "(find('Helena') or find('Bob')) and not find('hello')")]
        [InlineData("~ 'e' order by Text desc take 3", "find('e') order by Text desc take 3")]
        public void EqualsCall(string shortForm, string call)
        {
            // arrange
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>();
            var written = Parser().Parse(shortForm);
            var called = Parser().Parse(call);

            // act
            var results = new[] { written, called }.Select(x => new[]
            {
                x.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(y => y.Id).ToList(),
                [.. x.ToQuery(WqlQueryMode.Translatable).Apply(Fixture.TestData.AsQueryable()).Select(y => y.Id)],
                [.. x.Apply(document).Select(y => y.Id)]
            }).ToList();

            // validation
            Assert.False(written.HasErrors, written.Error?.Message);
            Assert.NotEmpty(results[0][0]);
            Assert.All(results[0].Zip(results[1]), x => Assert.Equal(x.Second.Order(), x.First.Order()));
        }

        /// <summary>
        /// Tests that a statement prints the short form as it was written and the parser reads it back.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="text">The printed form.</param>
        [Theory]
        [InlineData("~ 'Helena'", "~ 'Helena'")]
        [InlineData("~ \"O'Brien\" and not ~ Bob", "(~ 'O''Brien' and not (~ 'Bob'))")]
        public void Text(string wql, string text)
        {
            // act
            var statement = Parser().Parse(wql);

            // validation
            Assert.Equal(text, statement.Filter.ToString());
            Assert.Equal(text, Parser().Parse(text).Filter.ToString());
        }

        /// <summary>
        /// Tests that the refusal of the predicate is the error of the statement in both forms.
        /// </summary>
        [Fact]
        public void Refusal()
        {
            // act
            var written = Parser().Parse("~ ''");
            var called = Parser().Parse("find('')");

            // validation
            Assert.Equal("test:find.empty", written.Error.Message);
            Assert.Equal(called.Error.Message, written.Error.Message);
            Assert.Equal(called.Error.Arguments, written.Error.Arguments);
        }

        /// <summary>
        /// Tests that the short form takes one constant and nothing else: neither an attribute nor
        /// the options of a word search nor a missing text.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("~")]
        [InlineData("~ Text")]
        [InlineData("~ 'Helena' ~80")]
        [InlineData("~ 'Helena' :2")]
        [InlineData("~ ('Helena')")]
        [InlineData("~ 'Helena' 'Bob'")]
        [InlineData("~ 'Helena")]
        [InlineData("~ and Text ~ 'Bob'")]
        public void Malformed(string wql)
        {
            Assert.True(Parser().Parse(wql).HasErrors);
        }

        /// <summary>
        /// Tests that the short form is refused as before while the application names no predicate,
        /// or one that is not registered.
        /// </summary>
        [Fact]
        public void NotNamed()
        {
            // arrange
            var plain = new WqlParser<UnitTestIndexTestDocumentA>();
            var unnamed = new WqlParser<UnitTestIndexTestDocumentA>();
            unnamed.RegisterPredicate(Find());
            var unregistered = new WqlParser<UnitTestIndexTestDocumentA> { TextPredicate = "find" };

            // validation
            Assert.All([plain, unnamed, unregistered], x =>
            {
                Assert.False(x.AcceptsTextForm);
                Assert.True(x.Parse("~ 'Helena'").HasErrors);
            });
            Assert.True(Parser().AcceptsTextForm);
        }

        /// <summary>
        /// Tests that a word search on an attribute stays one, whatever the short form calls.
        /// </summary>
        [Fact]
        public void AttributeKeepsOperator()
        {
            // arrange
            var calls = new List<object>();

            // act
            var statement = Parser(calls).Parse("Text ~ 'Helena' ~80 :2");

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.IsType<WqlExpressionNodeFilterConditionBinaryLike<UnitTestIndexTestDocumentA>>(statement.Filter.Condition);
            Assert.Empty(calls);
        }

        /// <summary>
        /// Tests that the short form begins a condition as argument of a predicate that accepts one.
        /// </summary>
        [Fact]
        public void Subquery()
        {
            // arrange
            var parser = Parser();
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentA>("matching", arguments =>
                ((WqlSubquery<UnitTestIndexTestDocumentA>)arguments[0]).ToExpression(), index => index == 0));

            // act
            var nested = parser.Parse("matching(~ 'Helena')");
            var direct = parser.Parse("~ 'Helena'");

            // validation
            Assert.False(nested.HasErrors, nested.Error?.Message);
            Assert.Equal
            (
                direct.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id),
                nested.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id)
            );
        }

        /// <summary>
        /// Tests that the analysis of a prompt reads the short form as the begin of a condition that
        /// awaits a value, without asking the predicate.
        /// </summary>
        /// <param name="wql">The statement typed so far.</param>
        /// <param name="valid">Whether the statement is complete.</param>
        /// <param name="expected">One of the token types that may follow.</param>
        [Theory]
        [InlineData("~", false, WqlExpressionType.Parameter)]
        [InlineData("Text = 'a' and ~", false, WqlExpressionType.Parameter)]
        [InlineData("~ 'Helena'", true, WqlExpressionType.LogicalOperator)]
        [InlineData("(~ 'Helena'", false, WqlExpressionType.CloseParenthesis)]
        public void Analyze(string wql, bool valid, WqlExpressionType expected)
        {
            // arrange
            var calls = new List<object>();

            // act
            var lookahead = Parser(calls).Analyze(wql);

            // validation
            Assert.Equal(valid, lookahead.IsValidSoFar);
            Assert.Contains(expected, lookahead.Items.Last().ExpectedNextTokens);
            Assert.Contains(lookahead.Items, x => x.ExpressionType == WqlExpressionType.Predicate);
            Assert.DoesNotContain(lookahead.Items, x => x.ExpressionType == WqlExpressionType.Operator && x.Token.Value == "~");
            Assert.Empty(calls);
        }

        /// <summary>
        /// Tests that the index manager hands the name to its parsers, and withdraws it again.
        /// </summary>
        [Fact]
        public void IndexManagerNamesPredicate()
        {
            // arrange
            var manager = Fixture.IndexManager;
            manager.RegisterWqlPredicate(Find());

            // act
            var before = manager.CreateWqlParser<UnitTestIndexTestDocumentA>().Parse("~ 'Helena'").HasErrors;
            manager.RegisterWqlTextPredicate<UnitTestIndexTestDocumentA>("find");
            var named = manager.Retrieve<UnitTestIndexTestDocumentA>("~ 'Helena'").Count();
            manager.RemoveWqlTextPredicate<UnitTestIndexTestDocumentA>();
            var after = manager.CreateWqlParser<UnitTestIndexTestDocumentA>().Parse("~ 'Helena'").HasErrors;
            manager.RemoveWqlPredicate<UnitTestIndexTestDocumentA>("find");

            // validation
            Assert.True(before);
            Assert.True(named > 0);
            Assert.True(after);
        }
    }
}
