using System.Globalization;
using System.Reflection;
using WebExpress.WebIndex.Test.Fixture;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Predicate;
using WebExpress.WebIndex.Wql.Ranking;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests the order by relevance: items whose title holds the searched text stand before those
    /// that hold it elsewhere, the item changed last first among equals.
    /// </summary>
    public sealed class UnitTestWqlRanking : IDisposable
    {
        /// <summary>
        /// The items: the number is the day of the change, so a higher one was changed later.
        /// </summary>
        private static readonly Note[] Notes =
        [
            Item(1, "Server room", "Keys and access"),
            Item(2, "Cooling", "The server room needs air"),
            Item(3, "Server", "Every server has a name, a server needs power"),
            Item(4, "Printer", "Paper and toner"),
            Item(5, "Network", "Connects each server"),
            Item(6, "Rack", "Holds a switch"),
            Item(7, "Switch for a server", "Ports")
        ];

        /// <summary>
        /// Returns the index the statements run against.
        /// </summary>
        private WebIndex.IndexManager IndexManager { get; } = new IndexManagerTest();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public UnitTestWqlRanking()
        {
            var context = new IndexContext();
            context.IndexDirectory = Path.Combine(context.IndexDirectory, Path.GetFileNameWithoutExtension(Path.GetRandomFileName()));

            typeof(IndexManagerTest)
                .GetMethod("Initialization", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(IndexManager, [context]);

            IndexManager.Create<Note>(CultureInfo.GetCultureInfo("en"), IndexType.Memory);
            IndexManager.ReIndex(Notes);
            IndexManager.RegisterWqlRanking(Ranking());
            IndexManager.RegisterWqlTextPredicate<Note>("find");
            IndexManager.RegisterWqlPredicate(new WqlTextPredicate<Note>("find", arguments => WqlTextHits<Note>.Of
            (
                Holding(arguments, x => x.Title + " " + x.Body),
                Holding(arguments, x => x.Title)
            )));
        }

        /// <summary>
        /// Releases the index.
        /// </summary>
        public void Dispose()
        {
            IndexManager.Dispose();

            if (Directory.Exists(IndexManager.Context.IndexDirectory))
            {
                Directory.Delete(IndexManager.Context.IndexDirectory, true);
            }
        }

        /// <summary>
        /// Tests the order of the hits, against the index, in memory and for a query provider alike.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The numbers of the items in their order.</param>
        [Theory]
        // a title outranks every number of hits in the body; equals follow the last change
        [InlineData("Title ~ 'server' or Body ~ 'server'", "7 3 1 5 2")]
        [InlineData("Title ~ 'server' or Body ~ 'server' order by relevance", "7 3 1 5 2")]
        [InlineData("Title ~ 'server' or Body ~ 'server' order by RELEVANCE desc", "7 3 1 5 2")]
        [InlineData("Title ~ 'server' or Body ~ 'server' order by relevance asc", "5 2 7 3 1")]
        [InlineData("~ 'server'", "7 3 1 5 2")]
        [InlineData("find('server')", "7 3 1 5 2")]
        [InlineData("find('server') order by relevance", "7 3 1 5 2")]
        // two texts: both in the title, one in the title and one in the body, one in the title alone
        [InlineData("Title ~ 'server' or Body ~ 'server' or Title ~ 'switch' or Body ~ 'switch'", "7 3 1 6 5 2")]
        [InlineData("~ 'server' or ~ 'room'", "1 7 3 2 5")]
        // an order of its own stays the only one
        [InlineData("Title ~ 'server' or Body ~ 'server' order by Title", "5 1 2 3 7")]
        [InlineData("~ 'server' order by Changed", "1 2 3 5 7")]
        // the ranking as second key, and refined by an attribute
        [InlineData("~ 'server' order by Kind, relevance", "7 3 1 5 2")]
        [InlineData("~ 'server' order by relevance, Changed", "1 3 7 2 5")]
        // the page is cut out of the ranked result
        [InlineData("~ 'server' take 2", "7 3")]
        [InlineData("~ 'server' skip 2 take 2", "1 5")]
        [InlineData("~ 'server' skip 4 take 2", "2")]
        // a negated search selects without ranking, so the last change decides
        [InlineData("not Body ~ 'server'", "7 6 4 1")]
        [InlineData("~ 'server' and not Title ~ 'room'", "7 3 5 2")]
        public void Order(string wql, string expected)
        {
            // arrange
            var statement = IndexManager.CreateWqlParser<Note>().Parse(wql);
            Assert.False(statement.HasErrors, statement.Error?.Message);
            var numbers = expected.Split(' ').Select(int.Parse).ToArray();

            if (wql.EndsWith("order by Title"))
            {
                numbers = [.. numbers.OrderBy(x => Notes[x - 1].Title)];
            }

            // act
            var indexed = statement.Apply(IndexManager.GetIndexDocument<Note>()).Select(x => x.Changed.Day);
            var inMemory = statement.ToQuery().Apply(Notes.AsQueryable()).Select(x => x.Changed.Day);
            var translatable = statement.ToQuery(WqlQueryMode.Translatable).Apply(Notes.AsQueryable()).Select(x => x.Changed.Day);

            // validation
            Assert.Equal(numbers, inMemory);
            Assert.Equal(numbers, translatable);
            Assert.Equal(numbers, indexed);
        }

        /// <summary>
        /// Tests which statements are ranked: those that name the ranking, and those that search a
        /// text with <c>~</c> without naming an order.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="ranked">Whether it is ranked.</param>
        [Theory]
        [InlineData("Title ~ 'server'", true)]
        [InlineData("~ 'server'", true)]
        [InlineData("Kind = 1 and (Changed is not null or not Title ~ 'server')", true)]
        [InlineData("Kind = 1 order by relevance", true)]
        [InlineData("order by relevance", true)]
        [InlineData("Title ~ 'server' order by Title", false)]
        [InlineData("Title !~ 'server'", false)]
        [InlineData("Title = 'server'", false)]
        [InlineData("Title contains 'server'", false)]
        [InlineData("Kind = 1", false)]
        [InlineData("", false)]
        public void IsRanked(string wql, bool ranked)
        {
            // act
            var statement = IndexManager.CreateWqlParser<Note>().Parse(wql);

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(ranked, statement.IsRanked);
        }

        /// <summary>
        /// Tests that a statement that is not ranked carries no order into its query, so its
        /// result follows the source as before.
        /// </summary>
        [Fact]
        public void UnrankedKeepsSourceOrder()
        {
            // act
            var query = IndexManager.CreateWqlParser<Note>().Parse("Kind = 1").ToQuery();

            // validation
            Assert.Empty(query.OrderBys);
            Assert.Equal(Notes.Select(x => x.Id), query.Apply(Notes.AsQueryable()).Select(x => x.Id));
        }

        /// <summary>
        /// Tests that without a ranking the word is an unknown attribute and a text search keeps the
        /// order of its source.
        /// </summary>
        [Fact]
        public void WithoutRanking()
        {
            // arrange
            IndexManager.RemoveWqlRanking<Note>();
            var parser = IndexManager.CreateWqlParser<Note>();

            // validation
            Assert.Equal("webexpress.webindex:wql.attribute_unknown", parser.Parse("order by relevance").Error?.Message);
            Assert.False(parser.Parse("Title ~ 'server'").IsRanked);
            Assert.Empty(parser.Parse("Title ~ 'server'").ToQuery().OrderBys);
        }

        /// <summary>
        /// Tests that a property of the item named like the ranking stays the property, while a
        /// registered attribute does not hide the ranking.
        /// </summary>
        [Fact]
        public void NameTaken()
        {
            // arrange
            var property = new WqlParser<Note> { Ranking = new WqlTextRanking<Note>("kind", ["Title"]) };
            var attribute = new WqlParser<Note> { Ranking = Ranking() };
            attribute.RegisterAttribute(new WebIndex.Wql.WqlAttribute<Note, int>("Relevance", x => x.Kind));

            // validation
            Assert.False(property.Parse("order by kind").IsRanked);
            Assert.True(attribute.Parse("order by relevance").IsRanked);
            Assert.False(attribute.Parse("Relevance = 1").HasErrors);
        }

        /// <summary>
        /// Tests that a ranked order is printed in a form the parser reads back.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="order">The printed order.</param>
        [Theory]
        [InlineData("order by relevance", "order by relevance desc")]
        [InlineData("order by relevance asc, Title", "order by relevance asc, Title asc")]
        public void Text(string wql, string order)
        {
            // arrange
            var parser = IndexManager.CreateWqlParser<Note>();

            // validation
            Assert.Equal(order, parser.Parse(wql).Order.ToString());
            Assert.Equal(order, parser.Parse(order).Order.ToString());
        }

        /// <summary>
        /// Creates the ranking of the tests.
        /// </summary>
        /// <returns>The ranking.</returns>
        private static WqlTextRanking<Note> Ranking()
        {
            return new WqlTextRanking<Note>("relevance", ["Title"], (x => x.Changed, true), (x => x.Id, false));
        }

        /// <summary>
        /// Returns the ids of the items that hold the text of a call.
        /// </summary>
        /// <param name="arguments">The arguments of the call.</param>
        /// <param name="place">The text that is searched.</param>
        /// <returns>The ids.</returns>
        private static IEnumerable<Guid> Holding(IReadOnlyList<object> arguments, Func<Note, string> place)
        {
            return Notes.Where(x => place(x).Contains((string)arguments[0], StringComparison.OrdinalIgnoreCase)).Select(x => x.Id);
        }

        /// <summary>
        /// Creates an item.
        /// </summary>
        /// <param name="day">The day of the last change.</param>
        /// <param name="title">The title.</param>
        /// <param name="body">The body.</param>
        /// <returns>The item.</returns>
        private static Note Item(int day, string title, string body)
        {
            return new Note { Id = new Guid(day, 0, 0, new byte[8]), Title = title, Body = body, Changed = new DateTime(2026, 1, day), Kind = 1 };
        }

        /// <summary>
        /// The item of the tests.
        /// </summary>
        public sealed class Note : IIndexItem
        {
            /// <summary>
            /// Gets or sets the id.
            /// </summary>
            public Guid Id { get; set; }

            /// <summary>
            /// Gets or sets the title.
            /// </summary>
            public string Title { get; set; }

            /// <summary>
            /// Gets or sets the body.
            /// </summary>
            public string Body { get; set; }

            /// <summary>
            /// Gets or sets the time of the last change.
            /// </summary>
            public DateTime Changed { get; set; }

            /// <summary>
            /// Gets or sets a number every item shares.
            /// </summary>
            public int Kind { get; set; }
        }
    }
}
