using System.Linq.Expressions;
using System.Reflection;
using WebExpress.WebIndex.Test.Document;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using Xunit;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests the registered attributes of WQL: values an application computes for an item,
    /// named in a statement like a property.
    /// </summary>
    /// <param name="fixture">The index with the test documents.</param>
    public class UnitTestWqlAttributes(UnitTestIndexFixtureWqlA fixture) : IClassFixture<UnitTestIndexFixtureWqlA>
    {
        /// <summary>
        /// Returns the test context.
        /// </summary>
        protected UnitTestIndexFixtureWqlA Fixture { get; } = fixture;

        /// <summary>
        /// Builds a parser that knows the length of the text as <c>Länge</c> and the text in
        /// capitals as <c>Shout</c>.
        /// </summary>
        /// <returns>The parser.</returns>
        private static WqlParser<UnitTestIndexTestDocumentA> Parser()
        {
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterAttribute(new WqlAttribute<UnitTestIndexTestDocumentA, int>("Länge", x => x.Text.Length));
            parser.RegisterAttribute(new WqlAttribute<UnitTestIndexTestDocumentA, string>("Shout", x => x.Text.ToUpper()));

            return parser;
        }

        /// <summary>
        /// Tests that a registered attribute filters by its value, in memory, translated and
        /// against the index alike, whatever case the statement writes it in.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The condition the matches meet.</param>
        [Theory]
        [InlineData("Länge > 10", "long")]
        [InlineData("länge <= 10", "short")]
        [InlineData("LÄNGE between 0 and 10", "short")]
        [InlineData("Shout ~ 'HELENA'", "helena")]
        [InlineData("not Länge > 10", "short")]
        [InlineData("Länge > 10 and Shout ~ 'HELENA'", "long helena")]
        public void Filter(string wql, string expected)
        {
            // arrange
            var statement = Parser().Parse(wql);
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>();
            var all = Fixture.TestData.ToList();
            var meets = expected switch
            {
                "long" => all.Where(x => x.Text.Length > 10),
                "short" => all.Where(x => x.Text.Length <= 10),
                "helena" => all.Where(x => x.Text.Contains("helena", StringComparison.OrdinalIgnoreCase)),
                _ => all.Where(x => x.Text.Length > 10 && x.Text.Contains("helena", StringComparison.OrdinalIgnoreCase))
            };

            // act
            var inMemory = statement.ToQuery().Apply(all.AsQueryable()).ToList();
            var translatable = statement.ToQuery(WqlQueryMode.Translatable).Apply(all.AsQueryable()).ToList();
            var indexed = statement.Apply(document).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(meets.Select(x => x.Id).OrderBy(x => x), inMemory.Select(x => x.Id).OrderBy(x => x));
            Assert.Equal(meets.Select(x => x.Id).OrderBy(x => x), translatable.Select(x => x.Id).OrderBy(x => x));
            Assert.Equal(meets.Select(x => x.Id).OrderBy(x => x), indexed.Select(x => x.Id).OrderBy(x => x));
        }

        /// <summary>
        /// Tests that a statement orders by a registered attribute.
        /// </summary>
        [Fact]
        public void Order()
        {
            // arrange
            var statement = Parser().Parse("Länge > 0 order by Länge desc");

            // act
            var lengths = statement.ToQuery().Apply(Fixture.TestData.AsQueryable()).Select(x => x.Text.Length).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(lengths.OrderByDescending(x => x), lengths);
        }

        /// <summary>
        /// Tests that a literal is checked against the type of a registered attribute and that
        /// an attribute nobody registered, or one that was removed, is unknown.
        /// </summary>
        [Fact]
        public void Refused()
        {
            // arrange
            var parser = Parser();
            parser.RemoveAttribute("Shout");

            // act
            var notNumber = parser.Parse("Länge = 'long'");
            var removed = parser.Parse("Shout ~ 'A'");
            var unregistered = new WqlParser<UnitTestIndexTestDocumentA>().Parse("Länge > 1");

            // validation
            Assert.True(notNumber.HasErrors);
            Assert.True(removed.HasErrors);
            Assert.True(unregistered.HasErrors);
        }

        /// <summary>
        /// Tests that a property of the item takes precedence over an attribute of its name.
        /// </summary>
        [Fact]
        public void PropertyTakesPrecedence()
        {
            // arrange
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterAttribute(new WqlAttribute<UnitTestIndexTestDocumentA, int>("Text", x => 1));

            // act
            var statement = parser.Parse("text ~ 'Helena'");

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(typeof(string), statement.Filter.Condition.Attribute.Type);
            Assert.Null(statement.Filter.Condition.Attribute.Registered);
        }

        /// <summary>
        /// Tests that a name a statement cannot write is refused when it is registered.
        /// </summary>
        /// <param name="name">The name.</param>
        [Theory]
        [InlineData("Story Points")]
        [InlineData("1st")]
        [InlineData("a.b")]
        [InlineData("x=y")]
        public void InvalidName(string name)
        {
            // arrange
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();

            // act and validation
            Assert.Throws<ArgumentException>(() => parser.RegisterAttribute(new WqlAttribute<UnitTestIndexTestDocumentA, int>(name, x => 1)));
        }

        /// <summary>
        /// Tests that an attribute which resolves its conditions itself is handed each
        /// condition as a test of its value, null included, and that its answer stands in for
        /// the condition in memory, translated and against the index alike.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The condition the matches meet.</param>
        [Theory]
        [InlineData("Stored > 10", "long")]
        [InlineData("Stored is null", "none")]
        [InlineData("Stored is not null", "some")]
        [InlineData("not Stored > 10", "not long")]
        [InlineData("Stored != 7", "not seven")]
        [InlineData("Stored in (7, 8)", "seven or eight")]
        [InlineData("Stored > 10 and text ~ 'helena'", "long helena")]
        public void Resolved(string wql, string expected)
        {
            // arrange
            var all = Fixture.TestData.ToList();
            var attribute = new StoredLength(all);
            var parser = new WqlParser<UnitTestIndexTestDocumentA>();
            parser.RegisterAttribute(attribute);
            var statement = parser.Parse(wql);
            var document = Fixture.IndexManager.GetIndexDocument<UnitTestIndexTestDocumentA>();
            int? stored(UnitTestIndexTestDocumentA x) => attribute.Values.TryGetValue(x.Id, out var value) ? value : null;
            var meets = expected switch
            {
                "long" => all.Where(x => stored(x) > 10),
                "none" => all.Where(x => stored(x) is null),
                "some" => all.Where(x => stored(x) is not null),
                "not long" => all.Where(x => !(stored(x) > 10)),
                "not seven" => all.Where(x => stored(x) != 7),
                "seven or eight" => all.Where(x => stored(x) is 7 or 8),
                _ => all.Where(x => stored(x) > 10 && x.Text.Contains("helena", StringComparison.OrdinalIgnoreCase))
            };

            // act
            var param = Expression.Parameter(typeof(UnitTestIndexTestDocumentA), "x");
            var expression = statement.Filter.ToExpression(param).ToString();
            var inMemory = statement.ToQuery().Apply(all.AsQueryable()).ToList();
            var translatable = statement.ToQuery(WqlQueryMode.Translatable).Apply(all.AsQueryable()).ToList();
            var indexed = statement.Apply(document).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.True(attribute.Resolutions > 0);
            Assert.DoesNotContain(nameof(StoredLength.Read), expression);
            Assert.Equal(meets.Select(x => x.Id).OrderBy(x => x), inMemory.Select(x => x.Id).OrderBy(x => x));
            Assert.Equal(meets.Select(x => x.Id).OrderBy(x => x), translatable.Select(x => x.Id).OrderBy(x => x));
            Assert.Equal(meets.Select(x => x.Id).OrderBy(x => x), indexed.Select(x => x.Id).OrderBy(x => x));
        }

        /// <summary>
        /// Tests that a condition comparing a resolved attribute with another attribute reads
        /// the value per item instead of being resolved.
        /// </summary>
        [Fact]
        public void ResolvedComparedWithAttribute()
        {
            // arrange
            var all = Fixture.TestData.ToList();
            var attribute = new StoredLength(all);
            var parser = Parser();
            parser.RegisterAttribute(attribute);
            var statement = parser.Parse("Stored = Länge");

            // act
            var matches = statement.ToQuery().Apply(all.AsQueryable()).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(0, attribute.Resolutions);
            Assert.Equal(all.Where(x => attribute.Values.ContainsKey(x.Id)).Select(x => x.Id).OrderBy(x => x), matches.Select(x => x.Id).OrderBy(x => x));
        }

        /// <summary>
        /// Tests that a source of attributes registered with the index manager is asked for
        /// every parser it creates, that an attribute of a name no statement can write is left
        /// out, and that a parser knows the attributes no longer once the source is removed.
        /// </summary>
        [Fact]
        public void Source()
        {
            // arrange
            var asked = 0;
            var all = Fixture.TestData.ToList();
            Func<IEnumerable<IWqlAttribute<UnitTestIndexTestDocumentA>>> source = () =>
            {
                asked++;

                return [new StoredLength(all), new WqlAttribute<UnitTestIndexTestDocumentA, int>("not a name", x => 1)];
            };

            // act
            Fixture.IndexManager.RegisterWqlAttributes(source);
            WqlParser<UnitTestIndexTestDocumentA> first, second;

            try
            {
                first = Fixture.IndexManager.CreateWqlParser<UnitTestIndexTestDocumentA>();
                second = Fixture.IndexManager.CreateWqlParser<UnitTestIndexTestDocumentA>();
            }
            finally
            {
                Fixture.IndexManager.RemoveWqlAttributes(source);
            }

            var removed = Fixture.IndexManager.CreateWqlParser<UnitTestIndexTestDocumentA>();

            // validation
            Assert.Equal(2, asked);
            Assert.False(first.Parse("Stored > 1").HasErrors);
            Assert.Equal(["Stored"], second.RegisteredAttributes.Select(x => x.Name));
            Assert.True(removed.Parse("Stored > 1").HasErrors);
        }

        /// <summary>
        /// An attribute whose value lives apart from the item, as a stored field would: the
        /// length of the text of every second item, none for the others.
        /// </summary>
        private sealed class StoredLength : IWqlResolvedAttribute<UnitTestIndexTestDocumentA>
        {
            private static readonly MethodInfo ReadMethod = typeof(StoredLength).GetMethod(nameof(Read));

            /// <summary>
            /// Returns the stored values by item.
            /// </summary>
            public Dictionary<Guid, int> Values { get; }

            /// <summary>
            /// Returns how often a condition was resolved.
            /// </summary>
            public int Resolutions { get; private set; }

            /// <summary>
            /// Returns the name a statement writes.
            /// </summary>
            public string Name => "Stored";

            /// <summary>
            /// Returns the type of the value.
            /// </summary>
            public Type Type => typeof(int?);

            /// <summary>
            /// Initializes a new instance of the class.
            /// </summary>
            /// <param name="items">The items, of which every second holds a value.</param>
            public StoredLength(IEnumerable<UnitTestIndexTestDocumentA> items)
            {
                Values = items.Where((x, i) => i % 2 == 0).ToDictionary(x => x.Id, x => x.Text.Length);
            }

            /// <summary>
            /// Reads the value of an item, which no store could do.
            /// </summary>
            /// <param name="values">The stored values.</param>
            /// <param name="id">The item.</param>
            /// <returns>The value, or null.</returns>
            public static int? Read(Dictionary<Guid, int> values, Guid id)
            {
                return values.TryGetValue(id, out var value) ? value : null;
            }

            /// <summary>
            /// Builds the expression that reads the value of an item.
            /// </summary>
            /// <param name="item">The parameter of the item.</param>
            /// <returns>The call of <see cref="Read"/>.</returns>
            public Expression ToExpression(ParameterExpression item)
            {
                return Expression.Call(ReadMethod, Expression.Constant(Values), Expression.Property(item, nameof(UnitTestIndexTestDocumentA.Id)));
            }

            /// <summary>
            /// Resolves a condition into the membership in the items whose value meets it.
            /// </summary>
            /// <param name="item">The parameter of the item.</param>
            /// <param name="condition">The condition as a test of the value.</param>
            /// <returns>The membership test.</returns>
            public Expression Resolve(ParameterExpression item, LambdaExpression condition)
            {
                Resolutions++;

                var test = (Func<int?, bool>)condition.Compile();
                var none = test(null);
                var ids = Values.Where(x => test(x.Value) != none).Select(x => x.Key).ToHashSet();
                var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(Guid)],
                    Expression.Constant(ids), Expression.Property(item, nameof(UnitTestIndexTestDocumentA.Id)));

                return none ? Expression.Not(contains) : contains;
            }
        }
    }
}
