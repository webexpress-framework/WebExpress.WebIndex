using System.Globalization;
using WebExpress.WebIndex.Test.Document;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Condition;
using WebExpress.WebIndex.Wql.Predicate;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests that a statement means one thing: the same value in every culture and on every
    /// execution path, the same verdict from the parser and from execution, and positions that
    /// point at the text the user typed.
    /// </summary>
    public class UnitTestWqlSoundness(UnitTestIndexFixtureWqlB fixture) : IClassFixture<UnitTestIndexFixtureWqlB>
    {
        private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        /// <summary>
        /// Returns the fixture whose prices are doubles held in a numeric reverse index.
        /// </summary>
        protected UnitTestIndexFixtureWqlB Fixture { get; } = fixture;

        /// <summary>
        /// Tests that an unquoted decimal literal reads, prints and reads again alike in a
        /// culture that groups digits with a point and in the invariant culture.
        /// </summary>
        [Theory]
        [InlineData("de-DE")]
        [InlineData("")]
        public void DecimalLiteralIgnoresCulture(string culture)
        {
            // arrange
            var parser = new WqlParser<UnitTestIndexTestDocumentG>() { Culture = CultureInfo.GetCultureInfo(culture) };
            var items = Documents(12.5m, 125m);

            // act
            var statement = parser.Parse("Price = 12.5");
            var reparsed = parser.Parse(statement.ToString());

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal("Price = 12.5", statement.ToString());
            Assert.Equal(statement.ToString(), reparsed.ToString());
            Assert.Equal([12.5m], statement.ToQuery().Apply(items.AsQueryable()).Select(x => x.Price));
            Assert.Equal([12.5m], reparsed.ToQuery().Apply(items.AsQueryable()).Select(x => x.Price));
        }

        /// <summary>
        /// Tests that a quoted number is still read in the parser's culture.
        /// </summary>
        [Fact]
        public void QuotedNumberFollowsCulture()
        {
            // arrange
            var parser = new WqlParser<UnitTestIndexTestDocumentG>() { Culture = German };
            var items = Documents(12.5m, 125m);

            // act
            var statement = parser.Parse("Price = '12,5'");

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal([12.5m], statement.ToQuery().Apply(items.AsQueryable()).Select(x => x.Price));
        }

        /// <summary>
        /// Tests that an integer beyond the precision of a double keeps its value as the
        /// argument of a function, on either side of the comparison.
        /// </summary>
        [Theory]
        [InlineData("Price = 9007199254740993")]
        [InlineData("Price = coalesce(9007199254740993, 0)")]
        [InlineData("coalesce(Price, 0) = 9007199254740993")]
        public void ScalarArgumentKeepsPrecision(string wql)
        {
            // arrange
            var items = Documents(9007199254740992m, 9007199254740993m);

            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal([9007199254740993m], statement.ToQuery().Apply(items.AsQueryable()).Select(x => x.Price));
        }

        /// <summary>
        /// Tests that a predicate receives the exact number computed by a function.
        /// </summary>
        [Fact]
        public void PredicateReceivesExactFunctionValue()
        {
            // arrange
            var bound = default(object);
            var parser = new WqlParser<UnitTestIndexTestDocumentG>();
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentG>("echo", arguments =>
            {
                bound = arguments[0];

                return x => true;
            }));

            // act
            var statement = parser.Parse("echo(coalesce(9007199254740993, 0))");

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(9007199254740993L, bound);
        }

        /// <summary>
        /// Tests that a literal a double cannot hold is refused, rather than answered
        /// differently by the reverse index and by the query.
        /// </summary>
        [Theory]
        [InlineData("Price = 1.00000000000000001")]
        [InlineData("Price < 1.00000000000000001")]
        [InlineData("Price between 1.00000000000000001 and 2")]
        public void LossyLiteralIsRefused(string wql)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentB>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.literal_not_convertible", statement.Error.Message);
        }

        /// <summary>
        /// Tests that the reverse index and the query select the same items for literals a
        /// double holds.
        /// </summary>
        [Theory]
        [InlineData("Price = 1")]
        [InlineData("Price < 1.5")]
        [InlineData("Price >= 98.5")]
        [InlineData("Price between 1 and 2")]
        [InlineData("Price between 0.5 and 2.5")]
        public void IndexAndQueryAgree(string wql)
        {
            // arrange
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentB>();

            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentB>().Parse(wql);
            var indexed = statement.Apply(document).Select(x => x.Id).OrderBy(x => x).ToList();
            var queried = statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Id).OrderBy(x => x).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.NotEmpty(queried);
            Assert.Equal(queried, indexed);
        }

        /// <summary>
        /// Tests that a path through the members of a nullable wrapper or through an indexer is
        /// refused when it is parsed, instead of failing when the query is built.
        /// </summary>
        [Theory]
        [InlineData("Optional.HasValue = true")]
        [InlineData("Optional.Value = 5")]
        [InlineData("order by Optional.Value")]
        [InlineData("order by Text.Chars")]
        [InlineData("Text.Chars = 'a'")]
        public void UnexecutablePathIsRefused(string wql)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.attribute_unknown", statement.Error.Message);
            Assert.Throws<ArgumentException>(() => WqlPropertyPath<UnitTestIndexTestDocumentG>.Parse(wql.Split(' ').First(x => x.Contains('.'))));
        }

        /// <summary>
        /// Tests that a nullable attribute is still reached as the value it wraps.
        /// </summary>
        [Fact]
        public void NullableAttributeRemainsReachable()
        {
            // arrange
            var items = Documents(1m, 2m);
            items[0].Optional = 5;

            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse("Optional = 5 order by Optional");
            var key = WqlPropertyPath<UnitTestIndexTestDocumentG>.Parse("Optional").ToKeySelector().Compile();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal([items[0].Id], statement.ToQuery().Apply(items.AsQueryable()).Select(x => x.Id));
            Assert.Equal(5, key(items[0]));
        }

        /// <summary>
        /// Tests that the properties offered for a path leave out what WQL refuses.
        /// </summary>
        [Fact]
        public void MembersMatchWhatParses()
        {
            // act
            var names = WqlPropertyMembers.Of(typeof(UnitTestWqlIgnore.HiddenDocument)).Select(x => x.Name).ToList();

            // validation
            Assert.DoesNotContain("Secret", names);
            Assert.DoesNotContain("Vault", names);
            Assert.Contains("Name", names);
            Assert.DoesNotContain(WqlPropertyMembers.Of(typeof(string)), x => x.Name == "Chars");
            Assert.DoesNotContain(WqlPropertyMembers.Of(typeof(int?)), x => x.Name is "HasValue" or "Value");
        }

        /// <summary>
        /// Tests that a malformed call within the arguments of a predicate is refused at the
        /// call, as it is in a condition, and that the predicate is never bound.
        /// </summary>
        [Theory]
        [InlineData("echo(len())", 5)]
        [InlineData("echo(now(1))", 5)]
        [InlineData("echo(abs(len()))", 9)]
        public void PredicateArgumentsAreValidated(string wql, int position)
        {
            // arrange
            var bound = false;
            var parser = new WqlParser<UnitTestIndexTestDocumentG>();
            parser.RegisterPredicate(new WqlPredicate<UnitTestIndexTestDocumentG>("echo", arguments =>
            {
                bound = true;

                return x => true;
            }));

            // act
            var statement = parser.Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.function_arity", statement.Error.Message);
            Assert.Equal(position, statement.Error.Position);
            Assert.False(bound);
            Assert.Equal("webexpress.webindex:wql.function_arity", parser.Parse("len() = 0").Error?.Message);
        }

        /// <summary>
        /// Tests that the tokens of a statement written without spaces start where their text
        /// starts.
        /// </summary>
        [Theory]
        [InlineData("Number=foo", new[] { 0, 6, 7 })]
        [InlineData("Number = foo", new[] { 0, 7, 9 })]
        [InlineData("Text=A", new[] { 0, 4, 5 })]
        [InlineData("Number>=5", new[] { 0, 6, 8 })]
        public void CompactTokensStartAtTheirText(string wql, int[] offsets)
        {
            // act
            var tokens = new WqlParser<UnitTestIndexTestDocumentG>().Analyze(wql).Items.Select(x => x.Token).ToList();

            // validation
            Assert.Equal(offsets, tokens.Select(x => x.Offset));

            foreach (var token in tokens)
            {
                Assert.Equal(token.Value, wql.Substring(token.Offset, token.Length));
            }
        }

        /// <summary>
        /// Tests that a quoted value with a doubled quote spans its source, so that the token
        /// after it starts where the source continues.
        /// </summary>
        [Fact]
        public void DoubledQuoteSpansItsSource()
        {
            // arrange
            const string wql = "Text = 'O''Brien' and Number = 1";

            // act
            var tokens = new WqlParser<UnitTestIndexTestDocumentG>().Analyze(wql).Items.Select(x => x.Token).ToList();
            var content = tokens.Single(x => x.Value == "O'Brien");

            // validation
            Assert.Equal(8, content.Offset);
            Assert.Equal("O''Brien".Length, content.Length);
            Assert.Equal('\'', wql[content.Offset + content.Length]);
            Assert.Equal(wql.IndexOf(" and", StringComparison.Ordinal) + 1, tokens.Single(x => x.Value == "and").Offset);
        }

        /// <summary>
        /// Tests that a calendar offset the calendar cannot reach is refused as a literal and
        /// yields no value when read from an item, instead of failing the query.
        /// </summary>
        [Theory]
        [InlineData("Number = month(1000000)")]
        [InlineData("Number = year(9999999999)")]
        [InlineData("Date = day(100000000)")]
        [InlineData("Number = month(coalesce(1000000, 0))")]
        public void CalendarOffsetOutOfRangeIsRefused(string wql)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.function_argument_range", statement.Error.Message);
        }

        /// <summary>
        /// Tests that a calendar offset read from an item that the calendar cannot reach
        /// matches nothing instead of failing the enumeration.
        /// </summary>
        [Theory]
        [InlineData("month(Number) = 1")]
        [InlineData("year(Price) = 2026")]
        [InlineData("day(Number) = '2026-01-01'")]
        [InlineData("month(Number) is null")]
        public void CalendarOffsetFromItemYieldsNoValue(string wql)
        {
            // arrange
            var items = Documents(99999999999m);
            items[0].Number = 1000000;

            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);
            var matches = statement.ToQuery().Apply(items.AsQueryable()).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(wql.EndsWith("is null") ? 1 : 0, matches.Count);
        }

        /// <summary>
        /// Tests that calendar offsets within range keep working.
        /// </summary>
        [Theory]
        [InlineData("Number = month(-1)")]
        [InlineData("Number = year(1)")]
        [InlineData("Date < day(-3)")]
        public void CalendarOffsetInRangeIsAccepted(string wql)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
        }

        /// <summary>
        /// Tests that paging keywords are recognized in any casing, as the other keywords are.
        /// </summary>
        [Theory]
        [InlineData("ORDER BY Number ASC TAKE 1", 1)]
        [InlineData("order by Number Skip 1 Take 1", 1)]
        [InlineData("Number > 0 SKIP 2", 1)]
        public void PagingKeywordsIgnoreCase(string wql, int count)
        {
            // arrange
            var items = Documents(1m, 2m, 3m);

            for (var i = 0; i < items.Count; i++)
            {
                items[i].Number = i + 1;
            }

            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(count, statement.ToQuery().Apply(items.AsQueryable()).Count());
        }

        /// <summary>
        /// Tests that the modifiers of a text search are accepted in either order.
        /// </summary>
        [Theory]
        [InlineData("Text ~ 'test' ~80 :1")]
        [InlineData("Text ~ 'test' :1 ~80")]
        [InlineData("Text ~ 'test' ~ 80 : 1")]
        [InlineData("Text ~ 'test' : 1 ~ 80")]
        public void ModifiersInEitherOrder(string wql)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);
            var condition = Assert.IsAssignableFrom<WqlExpressionNodeFilterConditionBinary<UnitTestIndexTestDocumentG>>(statement.Filter.Condition);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(80u, condition.Options.Similarity);
            Assert.Equal(1u, condition.Options.Distance);
            Assert.Equal("Text ~ 'test' ~80 :1", statement.ToString());
        }

        /// <summary>
        /// Tests that a modifier given twice is refused at its second occurrence.
        /// </summary>
        [Theory]
        [InlineData("Text ~ 'test' ~80 ~70", 18)]
        [InlineData("Text ~ 'test' :1 :2", 17)]
        [InlineData("Text ~ 'test' ~80 :1 ~70", 21)]
        public void DuplicateModifierIsRefused(string wql, int position)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.duplicate_option", statement.Error.Message);
            Assert.Equal(position, statement.Error.Position);
        }

        /// <summary>
        /// Tests that a missing operand is reported where it is missing.
        /// </summary>
        [Theory]
        [InlineData("Number =")]
        [InlineData("Number = ")]
        [InlineData("Text = 'a' and Number <")]
        public void MissingOperandIsReported(string wql)
        {
            // act
            var statement = new WqlParser<UnitTestIndexTestDocumentG>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.expected_value", statement.Error.Message);
            Assert.Equal(wql.Length, statement.Error.Position);
        }

        /// <summary>
        /// Creates one document per price.
        /// </summary>
        /// <param name="prices">The prices.</param>
        /// <returns>The documents.</returns>
        private static List<UnitTestIndexTestDocumentG> Documents(params decimal[] prices)
        {
            return [.. prices.Select(x => new UnitTestIndexTestDocumentG() { Id = Guid.NewGuid(), Price = x, Text = "test", Date = new DateTime(2026, 1, 1) })];
        }
    }
}
