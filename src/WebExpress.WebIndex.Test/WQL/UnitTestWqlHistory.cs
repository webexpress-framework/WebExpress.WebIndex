using System.Globalization;
using WebExpress.WebIndex.Test.Document;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.History;
using WebExpress.WebIndex.Wql.Predicate;
using Xunit;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests the conditions on former values: what is asked of the provider, and how its answer
    /// becomes the condition.
    /// </summary>
    /// <param name="fixture">The index with the test documents.</param>
    public class UnitTestWqlHistory(UnitTestIndexFixtureWqlA fixture) : IClassFixture<UnitTestIndexFixtureWqlA>
    {
        /// <summary>
        /// Returns the test context.
        /// </summary>
        protected UnitTestIndexFixtureWqlA Fixture { get; } = fixture;

        /// <summary>
        /// Tests that the answer filters in memory, in a translatable query and against the index
        /// alike, and that the negated operators turn it around.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="negated">Whether the answer is turned around.</param>
        [Theory]
        [InlineData("text was 'Bob'", false)]
        [InlineData("Text WAS Bob", false)]
        [InlineData("text was not 'Bob'", true)]
        [InlineData("not text was 'Bob'", true)]
        [InlineData("text was in ('Bob', 'Eve')", false)]
        [InlineData("text was not in ('Bob', 'Eve')", true)]
        [InlineData("text changed", false)]
        [InlineData("(text changed by 'Max' after '2026-01-01')", false)]
        [InlineData("text was 'Bob' during ('2026-01-01', '2026-02-01') order by text take 100", false)]
        public void Filter(string wql, bool negated)
        {
            // arrange
            var ids = Fixture.TestData.Take(3).Select(x => x.Id).ToList();
            var provider = new Provider { Answer = ids };
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>();
            var expected = Fixture.TestData.Select(x => x.Id).Where(x => ids.Contains(x) != negated).Order().ToList();

            // act
            var statement = Parser(provider).Parse(wql);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected, statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id).Order());
            Assert.Equal(expected, statement.ToQuery(WqlQueryMode.Translatable).Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id).Order());
            Assert.Equal(expected, statement.Apply(document).Select(x => x.Id).Order());
            Assert.Single(provider.Queries);
        }

        /// <summary>
        /// Tests that a former value is compared as = compares, and an absent one with null.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="value">The former value.</param>
        /// <param name="expected">Whether it matches.</param>
        [Theory]
        [InlineData("text was 'Max'", "Max Power", true)]
        [InlineData("text was 'max power'", "Max Power", true)]
        [InlineData("text was 'Max'", "Erika", false)]
        [InlineData("text was 'Max'", null, false)]
        [InlineData("text was null", null, true)]
        [InlineData("text was null", "Max", false)]
        [InlineData("text was in ('Max', 'Erika')", "Erika", true)]
        [InlineData("text was not 'Max'", "Max", true)]
        public void Value(string wql, string value, bool expected)
        {
            // arrange
            var provider = new Provider();

            // act
            var statement = Parser(provider).Parse(wql);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected, provider.Queries.Single().Matches(value));
        }

        /// <summary>
        /// Tests the period the qualifiers describe.
        /// </summary>
        /// <param name="qualifiers">The qualifiers.</param>
        /// <param name="inside">A moment within.</param>
        /// <param name="outside">A moment outside.</param>
        [Theory]
        [InlineData("after '2026-01-01'", "2026-01-01T00:00:01", "2026-01-01T00:00:00")]
        [InlineData("before '2026-01-01'", "2025-12-31T23:59:59", "2026-01-01T00:00:00")]
        [InlineData("before '2026-02-01' after '2026-01-01'", "2026-01-15T00:00:00", "2026-02-01T00:00:00")]
        [InlineData("during ('2026-01-01', '2026-01-31')", "2026-01-31T23:59:59", "2026-02-01T00:00:00")]
        [InlineData("during ('2026-01-01', '2026-01-31 12:00')", "2026-01-31T12:00:00", "2026-01-31T12:00:01")]
        [InlineData("during ('2026-01-01', '2026-01-31 00:00')", "2026-01-31T00:00:00", "2026-01-31T00:00:01")]
        [InlineData("during ('2026-01-01', '2026-01-31T00:00:00')", "2026-01-31T00:00:00", "2026-01-31T00:00:01")]
        [InlineData("during ('2026-01-31', '2026-01-31')", "2026-01-31T23:59:59", "2026-02-01T00:00:00")]
        public void Period(string qualifiers, string inside, string outside)
        {
            // arrange
            var provider = new Provider();

            // act
            var statement = Parser(provider).Parse($"text changed {qualifiers}");
            var query = provider.Queries.Single();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.True(query.IsChange);
            Assert.True(query.IsNarrowed);
            Assert.True(query.Contains(DateTime.Parse(inside, CultureInfo.InvariantCulture)));
            Assert.False(query.Contains(DateTime.Parse(outside, CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Tests that a value counts for a period it was held in, not only for the one it was set in.
        /// </summary>
        [Fact]
        public void Overlap()
        {
            // arrange
            var query = new WqlHistoryQuery("Text", typeof(string), _ => true, new DateTime(2026, 2, 1), new DateTime(2026, 3, 1));

            // validation
            Assert.True(query.Overlaps(new DateTime(2026, 1, 1), null));
            Assert.True(query.Overlaps(new DateTime(2026, 1, 1), new DateTime(2026, 2, 2)));
            Assert.False(query.Overlaps(new DateTime(2026, 1, 1), new DateTime(2026, 2, 1)));
            Assert.False(query.Overlaps(new DateTime(2026, 3, 1), null));
        }

        /// <summary>
        /// Tests the author.
        /// </summary>
        [Fact]
        public void Author()
        {
            // arrange
            var provider = new Provider();

            // act
            Parser(provider).Parse("text was 'Bob' by 'Max'");

            // validation
            Assert.True(provider.Queries.Single().IsAuthor("Max Power"));
            Assert.False(provider.Queries.Single().IsAuthor("Erika"));
            Assert.False(provider.Queries.Single().IsAuthor(null));
        }

        /// <summary>
        /// Tests the statements that are refused, without asking the history.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="message">The error.</param>
        [Theory]
        [InlineData("id was '3b597820-f1cb-480c-878f-e70585bbc84d'", "history_attribute")]
        [InlineData("upper(text) was 'Bob'", "history_attribute")]
        [InlineData("nothing was 'Bob'", "attribute_unknown")]
        [InlineData("text was text", "history_argument")]
        [InlineData("text was 'Bob' after 'soon'", "literal_not_convertible")]
        [InlineData("text was 'Bob' after null", "history_date")]
        [InlineData("text was 'Bob' after '2026-01-01' after '2026-01-02'", "history_duplicate")]
        [InlineData("text was 'Bob' during ('2026-01-01', '2026-01-02') before '2026-01-02'", "history_duplicate")]
        [InlineData("text was 'Bob' during ('2026-01-01')", "history_date")]
        [InlineData("text was 'Bob' during ('2026-01-21', '2026-01-18')", "history_period")]
        [InlineData("text changed after '2026-01-21' before '2026-01-18'", "history_period")]
        [InlineData("text changed before '2026-01-18' after '2026-01-18'", "history_period")]
        [InlineData("text was 'Bob' during '2026-01-01'", "expected_token")]
        [InlineData("text = 'Bob' after '2026-01-01'", "unexpected_token")]
        public void Refuse(string wql, string message)
        {
            // arrange
            var provider = new Provider();

            // act
            var statement = Parser(provider).Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal($"webexpress.webindex:wql.{message}", statement.Error.Message);
            Assert.Empty(provider.Queries);
        }

        /// <summary>
        /// Tests that a statement is refused where no history is kept, and that a provider refuses
        /// with its own words while its failure is passed on.
        /// </summary>
        [Fact]
        public void Provide()
        {
            // act
            var without = new WqlParser<UnitTestIndexTestDocumentA>().Parse("text changed");
            var refused = Parser(new Provider { Failure = new WqlPredicateArgumentException("my.key", 1) }).Parse("text changed");

            // validation
            Assert.Equal("webexpress.webindex:wql.history_unsupported", without.Error.Message);
            Assert.Equal("my.key", refused.Error.Message);
            Assert.Throws<WqlPredicateException>(() => Parser(new Provider { Failure = new TimeoutException() }).Parse("text changed"));
        }

        /// <summary>
        /// Tests that a statement prints in a form the parser reads back.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("Text was 'Bob' after '2026-01-01' before '2026-02-01' by 'Max'")]
        [InlineData("Text was not in ('Bob', 'Eve') during ('2026-01-01', '2026-02-01')")]
        [InlineData("Text changed by 'Max'")]
        public void Print(string wql)
        {
            // act
            var printed = Parser(new Provider()).Parse(wql).ToString();

            // validation
            Assert.Contains(wql, printed);
        }

        /// <summary>
        /// Tests that an analysis offers the qualifiers behind the condition, and asks no history.
        /// </summary>
        /// <param name="wql">The statement being typed.</param>
        [Theory]
        [InlineData("text was 'Bob'")]
        [InlineData("text changed")]
        [InlineData("text was in ('Bob')")]
        [InlineData("text changed by 'Max'")]
        public void Analyze(string wql)
        {
            // arrange
            var provider = new Provider();

            // act
            var lookahead = Parser(provider).Analyze(wql);

            // validation
            Assert.True(lookahead.IsValidSoFar);
            Assert.Contains(WqlExpressionType.HistoryQualifier, lookahead.Items.Last().ExpectedNextTokens);
            Assert.Contains(WqlExpressionType.LogicalOperator, lookahead.Items.Last().ExpectedNextTokens);
            Assert.Empty(provider.Queries);
        }

        /// <summary>
        /// Tests that the parsers of the index manager know the registered provider.
        /// </summary>
        [Fact]
        public void Register()
        {
            // arrange
            var provider = new Provider();

            // act
            Fixture.IndexManager.RegisterWqlHistory(provider);
            var registered = Fixture.IndexManager.CreateWqlParser<UnitTestIndexTestDocumentA>().HistoryProvider;
            Fixture.IndexManager.RemoveWqlHistory<UnitTestIndexTestDocumentA>();

            // validation
            Assert.Same(provider, registered);
            Assert.Null(Fixture.IndexManager.CreateWqlParser<UnitTestIndexTestDocumentA>().HistoryProvider);
        }

        /// <summary>
        /// Builds a parser with a provider.
        /// </summary>
        /// <param name="provider">The provider.</param>
        /// <returns>The parser.</returns>
        private static WqlParser<UnitTestIndexTestDocumentA> Parser(Provider provider)
        {
            return new WqlParser<UnitTestIndexTestDocumentA> { HistoryProvider = provider };
        }

        /// <summary>
        /// A provider that notes what it is asked.
        /// </summary>
        private sealed class Provider : IWqlHistoryProvider<UnitTestIndexTestDocumentA>
        {
            /// <summary>
            /// Gets the queries.
            /// </summary>
            public List<WqlHistoryQuery> Queries { get; } = [];

            /// <summary>
            /// Gets or sets the answer.
            /// </summary>
            public IEnumerable<Guid> Answer { get; init; } = [];

            /// <summary>
            /// Gets or sets the exception thrown instead of an answer.
            /// </summary>
            public Exception Failure { get; init; }

            /// <summary>
            /// Returns whether the history of an attribute is recorded.
            /// </summary>
            /// <param name="attribute">The attribute.</param>
            /// <returns>True for the text.</returns>
            public bool Supports(string attribute)
            {
                return string.Equals(attribute, "Text", StringComparison.OrdinalIgnoreCase);
            }

            /// <summary>
            /// Notes a query and answers it.
            /// </summary>
            /// <param name="query">The query.</param>
            /// <returns>The answer.</returns>
            public IEnumerable<Guid> Find(WqlHistoryQuery query)
            {
                Queries.Add(query);

                return Failure is null ? Answer : throw Failure;
            }
        }
    }
}
