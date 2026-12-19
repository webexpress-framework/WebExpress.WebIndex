using System.Linq.Expressions;
using WebExpress.WebIndex.Wql;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests registered attributes a statement reaches into with a path
    /// (<see cref="IWqlPathAttribute{TIndexItem}"/>), at any depth.
    /// </summary>
    public class UnitTestWqlPathAttributes
    {
        /// <summary>
        /// The documents of the tests.
        /// </summary>
        private static readonly PathDocument[] Documents =
        [
            new() { Number = 1, Text = "ab" },
            new() { Number = 2, Text = "abcd" },
            new() { Number = 3, Text = "abcdef" }
        ];

        /// <summary>
        /// Tests that a path into a registered attribute filters by the attribute the path
        /// answers, in any casing and at any depth.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The numbers of the matches.</param>
        [Theory]
        [InlineData("Word = 'abcd'", "2")]
        [InlineData("Word.Length > 3", "2 3")]
        [InlineData("word.length = 2", "1")]
        [InlineData("Word.Upper = 'ABCDEF'", "3")]
        [InlineData("Word.Upper.Length between 3 and 4", "2")]
        [InlineData("Word.Length > 1 and Number != 3", "1 2")]
        [InlineData("Number = Word.Length", "")]
        public void Filter(string wql, string expected)
        {
            // arrange
            var statement = Parser().Parse(wql);

            // act
            var numbers = statement.ToQuery().Apply(Documents.AsQueryable()).Select(x => x.Number).Order().ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse), numbers);
        }

        /// <summary>
        /// Tests that an ordering by a path reads the attribute the path answers.
        /// </summary>
        [Fact]
        public void Order()
        {
            // act
            var numbers = Parser().Parse("Number > 0 order by Word.Length desc")
                .ToQuery()
                .Apply(Documents.AsQueryable())
                .Select(x => x.Number)
                .ToList();

            // validation
            Assert.Equal([3, 2, 1], numbers);
        }

        /// <summary>
        /// Tests that a path naming no member, a path into an attribute that is no path
        /// attribute and a path beyond the last member count as unknown attributes.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("Word.Missing = 1")]
        [InlineData("Plain.Length = 1")]
        [InlineData("Word.Length.Value = 1")]
        [InlineData("Missing.Length = 1")]
        public void Unknown(string wql)
        {
            // act
            var statement = Parser().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.attribute_unknown", statement.Error.Message);
        }

        /// <summary>
        /// Tests the attributes a parser finds by name.
        /// </summary>
        [Fact]
        public void FindAttribute()
        {
            // arrange
            var parser = Parser();

            // validation
            Assert.Equal("Word", parser.FindAttribute("word")?.Name);
            Assert.Equal("Word.Upper.Length", parser.FindAttribute("Word.upper.length")?.Name);
            Assert.Equal(typeof(int), parser.FindAttribute("Word.Length")?.Type);
            Assert.Null(parser.FindAttribute("Word."));
            Assert.Null(parser.FindAttribute(".Length"));
            Assert.Null(parser.FindAttribute("Number"));
            Assert.Null(parser.FindAttribute(null));
            Assert.Equal(["Length", "Upper"], ((IWqlPathAttribute<PathDocument>)parser.FindAttribute("Word")).Members);
        }

        /// <summary>
        /// Returns a parser that knows the path attribute <c>Word</c> and the plain attribute
        /// <c>Plain</c>.
        /// </summary>
        /// <returns>The parser.</returns>
        private static WqlParser<PathDocument> Parser()
        {
            var parser = new WqlParser<PathDocument>();

            parser.RegisterAttribute(new TextPath("Word", x => x.Text));
            parser.RegisterAttribute(new WqlAttribute<PathDocument, string>("Plain", x => x.Text));

            return parser;
        }

        /// <summary>
        /// A path attribute over a text: <c>Length</c> is its length, <c>Upper</c> the text in
        /// upper case, again a path attribute.
        /// </summary>
        /// <param name="name">The name of the attribute, the whole path.</param>
        /// <param name="read">Reads the text of a document.</param>
        private sealed class TextPath(string name, Expression<Func<PathDocument, string>> read) : IWqlPathAttribute<PathDocument>
        {
            /// <summary>
            /// Returns the name a statement writes.
            /// </summary>
            public string Name { get; } = name;

            /// <summary>
            /// Returns the type of the value.
            /// </summary>
            public Type Type => typeof(string);

            /// <summary>
            /// Returns the names a path continues with.
            /// </summary>
            public IEnumerable<string> Members => ["Length", "Upper"];

            /// <summary>
            /// Returns the attribute of a path into the text.
            /// </summary>
            /// <param name="path">The path after the attribute.</param>
            /// <returns>The attribute, or null.</returns>
            public IWqlAttribute<PathDocument> Member(string path)
            {
                var dot = path.IndexOf('.');
                var head = dot < 0 ? path : path[..dot];
                var rest = dot < 0 ? null : path[(dot + 1)..];
                var x = read.Parameters[0];

                if (string.Equals(head, "Length", StringComparison.OrdinalIgnoreCase))
                {
                    return rest is null
                        ? new WqlAttribute<PathDocument, int>(Name + ".Length", Expression.Lambda<Func<PathDocument, int>>(Expression.Property(read.Body, nameof(string.Length)), x))
                        : null;
                }

                if (string.Equals(head, "Upper", StringComparison.OrdinalIgnoreCase))
                {
                    var upper = new TextPath(Name + ".Upper", Expression.Lambda<Func<PathDocument, string>>(Expression.Call(read.Body, typeof(string).GetMethod(nameof(string.ToUpperInvariant), Type.EmptyTypes)), x));

                    return rest is null ? upper : upper.Member(rest);
                }

                return null;
            }

            /// <summary>
            /// Builds the expression that reads the text of a document.
            /// </summary>
            /// <param name="item">The parameter of the document.</param>
            /// <returns>The expression.</returns>
            public Expression ToExpression(ParameterExpression item)
            {
                return new Replace(read.Parameters[0], item).Visit(read.Body);
            }
        }

        /// <summary>
        /// Replaces a parameter of an expression.
        /// </summary>
        /// <param name="from">The parameter to replace.</param>
        /// <param name="to">The expression that takes its place.</param>
        private sealed class Replace(ParameterExpression from, Expression to) : ExpressionVisitor
        {
            /// <summary>
            /// Replaces the parameter.
            /// </summary>
            /// <param name="node">The parameter.</param>
            /// <returns>The replacement, or the parameter.</returns>
            protected override Expression VisitParameter(ParameterExpression node)
            {
                return node == from ? to : base.VisitParameter(node);
            }
        }

        /// <summary>
        /// A document with a number and a text.
        /// </summary>
        public class PathDocument : IIndexItem
        {
            /// <summary>
            /// Returns the identifier the index requires.
            /// </summary>
            public Guid Id { get; set; }

            /// <summary>
            /// Returns or sets the number.
            /// </summary>
            public int Number { get; set; }

            /// <summary>
            /// Returns or sets the text.
            /// </summary>
            public string Text { get; set; }
        }
    }
}
