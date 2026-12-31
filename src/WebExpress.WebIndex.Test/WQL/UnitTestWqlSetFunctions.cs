using WebExpress.WebIndex.Test.Document;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Function;
using WebExpress.WebIndex.Wql.Predicate;
using Xunit;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests the WQL functions whose value is a set: they stand after in and not in, alone or
    /// within the list, and nowhere else.
    /// </summary>
    /// <param name="fixture">The index with the test documents.</param>
    public class UnitTestWqlSetFunctions(UnitTestIndexFixtureWqlA fixture) : IClassFixture<UnitTestIndexFixtureWqlA>
    {
        private static readonly Guid John = new("3b597820-f1cb-480c-878f-e70585bbc84d");
        private static readonly Guid Dave = new("d3ded093-69be-458b-abeb-7516c970371b");

        /// <summary>
        /// Returns the test context.
        /// </summary>
        protected UnitTestIndexFixtureWqlA Fixture { get; } = fixture;

        /// <summary>
        /// Builds a parser that knows the test functions.
        /// </summary>
        /// <returns>The parser.</returns>
        private static WqlParser<UnitTestIndexTestDocumentA> Parser()
        {
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterFunction<NamesFunction<UnitTestIndexTestDocumentA>>();
            parser.RegisterFunction<IdsFunction<UnitTestIndexTestDocumentA>>();
            parser.RegisterFunction<NothingFunction<UnitTestIndexTestDocumentA>>();

            return parser;
        }

        /// <summary>
        /// Tests that the values of a set function join the list of in and not in, in memory,
        /// in a translatable query and against the index alike.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="count">The expected number of matches.</param>
        [Theory]
        [InlineData("text in names()", 4)]
        [InlineData("text IN Names()", 4)]
        [InlineData("text in (names())", 4)]
        [InlineData("text in ('Alice', names())", 5)]
        [InlineData("text not in names()", 7)]
        [InlineData("text in nothing()", 0)]
        [InlineData("text not in nothing()", 11)]
        [InlineData("text in ('Alice', nothing())", 2)]
        [InlineData("id in ids()", 2)]
        [InlineData("id not in ids()", 9)]
        [InlineData("text in names() and text ~ 'Bob'", 3)]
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
            Assert.Equal(inMemory.Select(x => x.Id).OrderBy(x => x), translatable.Select(x => x.Id).OrderBy(x => x));
            Assert.Equal(inMemory.Select(x => x.Id).OrderBy(x => x), indexed.Select(x => x.Id).OrderBy(x => x));
        }

        /// <summary>
        /// Tests that a translatable query holds the values of a set function, and the words of
        /// a text search for the value of a function, as constants: a database receives no call
        /// it cannot translate.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("text in names()")]
        [InlineData("text not in ('Alice', names())")]
        [InlineData("id in ids()")]
        [InlineData("text = upper('bob')")]
        [InlineData("text ~ concat('hel', 'ena')")]
        public void Translatable(string wql)
        {
            // arrange
            var statement = Parser().Parse(wql);

            // act
            var expression = statement.ToQuery(WqlQueryMode.Translatable).Apply(Fixture.TestData.AsQueryable()).Expression.ToString();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.DoesNotContain(nameof(WqlExpressionBuilder.IsAnyOfValues), expression);
            Assert.DoesNotContain(nameof(WqlTextMatcher.IsMatch), expression);
        }

        /// <summary>
        /// Tests that a set function anywhere but after in and not in is an error.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("text = names()")]
        [InlineData("text ~ names()")]
        [InlineData("names() in ('Bob')")]
        [InlineData("names() = 'Bob'")]
        [InlineData("text ~ upper(names())")]
        [InlineData("text in (upper(names()))")]
        [InlineData("len(text) between nothing() and 3")]
        public void Misplaced(string wql)
        {
            // act
            var statement = Parser().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
        }

        /// <summary>
        /// Tests that a scalar function may stand for the list as well, as a single value.
        /// </summary>
        [Fact]
        public void ScalarForList()
        {
            // act
            var statement = Parser().Parse("text in upper('john')");
            var result = statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(2, result.Count);
        }

        /// <summary>
        /// Tests that the lookahead offers a set function after in, besides the opening
        /// parenthesis, and only where one is registered, and that it names the set functions.
        /// </summary>
        /// <param name="wql">The statement typed so far.</param>
        [Theory]
        [InlineData("text in")]
        [InlineData("text not in")]
        public void Lookahead(string wql)
        {
            // act
            var with = Parser().Analyze(wql);
            var without = new WqlParser<UnitTestIndexTestDocumentA>().Analyze(wql);
            var call = Parser().Analyze(wql + " names(").Items.LastOrDefault(x => x.ExpressionType is WqlExpressionType.Function or WqlExpressionType.SetFunction);

            // validation
            Assert.Equal([WqlExpressionType.OpenParenthesis, WqlExpressionType.SetFunction], with.ExpectedNextTokens.Order());
            Assert.Equal([WqlExpressionType.OpenParenthesis], without.ExpectedNextTokens);
            Assert.Equal(WqlExpressionType.SetFunction, call?.ExpressionType);
            Assert.Equal(["ids", "names", "nothing"], Parser().SetFunctionNames.Order());
            Assert.Contains("now", Parser().FunctionNames);
        }

        /// <summary>
        /// Tests that an open generic function whose constraints name a trait of the item types
        /// is registered and serves exactly the item types that carry the trait.
        /// </summary>
        [Fact]
        public void IndexManagerRegistersConstrainedOpenGenerics()
        {
            // arrange
            var manager = Fixture.IndexManager;

            try
            {
                // act
                manager.RegisterWqlFunction(typeof(TeamsFunction<>));

                // validation
                Assert.Contains("teams", manager.CreateWqlParser<TeamItem>().SetFunctionNames);
                Assert.DoesNotContain("teams", manager.CreateWqlParser<OtherItem>().FunctionNames);
                Assert.DoesNotContain("teams", manager.CreateWqlParser<UnitTestIndexTestDocumentA>().FunctionNames);
            }
            finally
            {
                manager.RemoveWqlFunction(typeof(TeamsFunction<>));
            }

            Assert.DoesNotContain("teams", manager.CreateWqlParser<TeamItem>().FunctionNames);
        }

        /// <summary>
        /// Tests that a constrained open function is refused when a predicate of an item type
        /// it admits carries its name, and registered beside one of a type it does not admit.
        /// </summary>
        [Fact]
        public void IndexManagerChecksConstrainedOpenGenericsAgainstPredicates()
        {
            // arrange
            var manager = Fixture.IndexManager;

            try
            {
                manager.RegisterWqlPredicate<OtherItem>(new WqlPredicate<OtherItem>("teams", _ => x => true));

                // act: OtherItem has no team, so the function does not reach its predicate
                manager.RegisterWqlFunction(typeof(TeamsFunction<>));
                manager.RemoveWqlFunction(typeof(TeamsFunction<>));
                manager.RegisterWqlPredicate<TeamItem>(new WqlPredicate<TeamItem>("teams", _ => x => true));

                // validation
                Assert.Throws<InvalidOperationException>(() => manager.RegisterWqlFunction(typeof(TeamsFunction<>)));
            }
            finally
            {
                manager.RemoveWqlFunction(typeof(TeamsFunction<>));
                manager.RemoveWqlPredicate<OtherItem>("teams");
                manager.RemoveWqlPredicate<TeamItem>("teams");
            }
        }

        /// <summary>
        /// Tests that the index manager closes an open generic function with the item type of
        /// every parser and that a closed function serves its own item type only.
        /// </summary>
        [Fact]
        public void IndexManagerRegistersOpenGenerics()
        {
            // arrange
            var manager = Fixture.IndexManager;

            try
            {
                // act
                manager.RegisterWqlFunction(typeof(NamesFunction<>));
                manager.RegisterWqlFunction<IdsFunction<OtherItem>>();

                var parser = manager.CreateWqlParser<UnitTestIndexTestDocumentA>();
                var others = manager.CreateWqlParser<OtherItem>();
                var result = manager.Retrieve<UnitTestIndexTestDocumentA>("text in names()").ToList();

                // validation
                Assert.Contains("names", parser.FunctionNames);
                Assert.DoesNotContain("ids", parser.FunctionNames);
                Assert.Contains("names", others.FunctionNames);
                Assert.Contains("ids", others.FunctionNames);
                Assert.Equal(4, result.Count);
            }
            finally
            {
                manager.RemoveWqlFunction(typeof(NamesFunction<>));
                manager.RemoveWqlFunction<IdsFunction<OtherItem>>();
            }

            Assert.DoesNotContain("names", manager.CreateWqlParser<UnitTestIndexTestDocumentA>().FunctionNames);
        }

        /// <summary>
        /// Tests that a type that is no function is refused.
        /// </summary>
        [Fact]
        public void IndexManagerRefusesNonFunctions()
        {
            Assert.Throws<ArgumentException>(() => Fixture.IndexManager.RegisterWqlFunction(typeof(string)));
            Assert.Throws<ArgumentException>(() => Fixture.IndexManager.RegisterWqlFunction(typeof(List<>)));
        }

        /// <summary>
        /// A set function of two names.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
        public sealed class NamesFunction<TIndexItem>() : WqlExpressionNodeFilterFunctionSet<TIndexItem>("names", 0, 0)
            where TIndexItem : IIndexItem
        {
            /// <summary>
            /// Returns the names.
            /// </summary>
            /// <param name="arguments">No arguments.</param>
            /// <returns>The names.</returns>
            protected override IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments)
            {
                return ["Dave", "John", null];
            }
        }

        /// <summary>
        /// A set function of two ids, one written as text.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
        public sealed class IdsFunction<TIndexItem>() : WqlExpressionNodeFilterFunctionSet<TIndexItem>("ids", 0, 0)
            where TIndexItem : IIndexItem
        {
            /// <summary>
            /// Returns the ids.
            /// </summary>
            /// <param name="arguments">No arguments.</param>
            /// <returns>The ids.</returns>
            protected override IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments)
            {
                return [John, Dave.ToString(), "no id"];
            }
        }

        /// <summary>
        /// A set function without values.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
        public sealed class NothingFunction<TIndexItem>() : WqlExpressionNodeFilterFunctionSet<TIndexItem>("nothing", 0, 0)
            where TIndexItem : IIndexItem
        {
            /// <summary>
            /// Returns no values.
            /// </summary>
            /// <param name="arguments">No arguments.</param>
            /// <returns>Nothing.</returns>
            protected override IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments)
            {
                return null;
            }
        }

        /// <summary>
        /// A trait of the application's item types that a function may demand.
        /// </summary>
        public interface IHasTeam
        {
            /// <summary>
            /// Returns the team.
            /// </summary>
            string Team { get; }
        }

        /// <summary>
        /// An item type of no index that carries a team.
        /// </summary>
        public sealed class TeamItem : IIndexItem, IHasTeam
        {
            /// <summary>
            /// Returns the id.
            /// </summary>
            public Guid Id { get; set; }

            /// <summary>
            /// Returns the team.
            /// </summary>
            public string Team { get; set; }
        }

        /// <summary>
        /// A set function only for items that carry a team.
        /// </summary>
        public sealed class TeamsFunction<TIndexItem>() : WqlExpressionNodeFilterFunctionSet<TIndexItem>("teams", 0, 0)
            where TIndexItem : IIndexItem, IHasTeam
        {
            /// <summary>
            /// Returns the teams.
            /// </summary>
            /// <param name="arguments">The arguments, none.</param>
            /// <returns>The teams.</returns>
            protected override IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments)
            {
                return ["Ops"];
            }
        }

        /// <summary>
        /// An item type of no index.
        /// </summary>
        public sealed class OtherItem : IIndexItem
        {
            /// <summary>
            /// Returns the id.
            /// </summary>
            public Guid Id { get; set; }
        }
    }
}
