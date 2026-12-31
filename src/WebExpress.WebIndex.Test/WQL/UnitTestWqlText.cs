using WebExpress.WebIndex.WebAttribute;
using WebExpress.WebIndex.Wql;

namespace WebExpress.WebIndex.Test.WQL
{
    /// <summary>
    /// Tests that a path ending in an object whose type marks a property with WqlText compares
    /// and sorts as that property, while an object without the mark stays no text.
    /// </summary>
    public class UnitTestWqlText
    {
        /// <summary>
        /// The documents of the tests.
        /// </summary>
        private static readonly TextDocument[] Documents =
        [
            new() { Id = 1, Owner = new TextOwner { Name = "Inventory", Code = 3 }, Plain = new PlainOwner { Name = "a" } },
            new() { Id = 2, Owner = new TextOwner { Name = "Development", Code = 1 }, Plain = new PlainOwner { Name = "b" } },
            new() { Id = 3, Owner = new TextOwner { Name = "Invoices", Code = 2 } },
            new() { Id = 4 }
        ];

        /// <summary>
        /// Tests that a condition on the object compares its marked property, in memory and in
        /// the form a query provider translates alike.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The ids of the matches.</param>
        [Theory]
        [InlineData("Owner ~ 'development'", "2")]
        [InlineData("Owner = 'development'", "2")]
        [InlineData("Owner != 'Inventory'", "2 3 4")]
        [InlineData("Owner starts with 'Inv'", "1 3")]
        [InlineData("Owner in ('Invoices', 'Development')", "2 3")]
        [InlineData("Owner is null", "4")]
        [InlineData("Owner is not null and Owner.Code > 1", "1 3")]
        [InlineData("Parent.Owner ~ 'development'", "1")]
        public void Filter(string wql, string expected)
        {
            // arrange
            var statement = Parse(wql);
            var items = Items();

            // act
            var exact = statement.ToQuery().Apply(items.AsQueryable()).Select(x => x.Id).Order();
            var translatable = statement.ToQuery(WqlQueryMode.Translatable).Apply(items.AsQueryable()).Select(x => x.Id).Order();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected.Split(' ').Select(int.Parse), exact);
            Assert.Equal(expected.Split(' ').Select(int.Parse), translatable);
        }

        /// <summary>
        /// Tests that an ordering by the object sorts by its marked property, an absent object
        /// first.
        /// </summary>
        [Fact]
        public void Order()
        {
            // arrange
            var statement = Parse("Id > 0 order by Owner asc");

            // act
            var ids = statement.ToQuery().Apply(Items().AsQueryable()).Select(x => x.Id).ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal([4, 2, 1, 3], ids);
        }

        /// <summary>
        /// Tests that the statement keeps the attribute as written, without the marked property.
        /// </summary>
        [Fact]
        public void KeepsName()
        {
            // act
            var statement = Parse("owner ~ 'development'");

            // validation
            Assert.Contains("Owner ~", statement.ToString());
            Assert.DoesNotContain("Owner.Name", statement.ToString());
        }

        /// <summary>
        /// Tests that an object whose type marks no property, or only a hidden one, is still
        /// no text.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("Plain ~ 'a'")]
        [InlineData("Hidden ~ 'a'")]
        public void UnmarkedIsNoText(string wql)
        {
            // act
            var statement = Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.text_required", statement.Error.Message);
        }

        /// <summary>
        /// Tests the property a type marks as its text.
        /// </summary>
        [Fact]
        public void TextOf()
        {
            // validation
            Assert.Equal(nameof(TextOwner.Name), WqlPropertyMembers.TextOf(typeof(TextOwner))?.Name);
            Assert.Null(WqlPropertyMembers.TextOf(typeof(PlainOwner)));
            Assert.Null(WqlPropertyMembers.TextOf(typeof(HiddenOwner)));
            Assert.Null(WqlPropertyMembers.TextOf(typeof(string)));
            Assert.Null(WqlPropertyMembers.TextOf(typeof(int?)));
        }

        /// <summary>
        /// Returns the documents, each but the first with the previous one as its parent.
        /// </summary>
        /// <returns>The documents.</returns>
        private static List<TextDocument> Items()
        {
            var items = Documents.Select(x => new TextDocument { Id = x.Id, Owner = x.Owner, Plain = x.Plain }).ToList();

            items[0].Parent = items[1];

            return items;
        }

        /// <summary>
        /// Parses a statement against the document.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <returns>The parsed statement.</returns>
        private static IWqlStatement<TextDocument> Parse(string wql)
        {
            return new WqlParser<TextDocument>().Parse(wql);
        }

        /// <summary>
        /// A document with references to objects with and without a text.
        /// </summary>
        public class TextDocument : IIndexItem
        {
            /// <summary>
            /// Returns or sets the id.
            /// </summary>
            public int Id { get; set; }

            /// <summary>
            /// Returns the identifier the index requires.
            /// </summary>
            Guid IIndexItem.Id => new(Id, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]);

            /// <summary>
            /// Returns or sets an object with a text.
            /// </summary>
            public TextOwner Owner { get; set; }

            /// <summary>
            /// Returns or sets an object without a text.
            /// </summary>
            public PlainOwner Plain { get; set; }

            /// <summary>
            /// Returns or sets an object whose text is hidden.
            /// </summary>
            public HiddenOwner Hidden { get; set; }

            /// <summary>
            /// Returns or sets the parent document.
            /// </summary>
            public TextDocument Parent { get; set; }
        }

        /// <summary>
        /// An object that compares as its name.
        /// </summary>
        public class TextOwner
        {
            /// <summary>
            /// Returns or sets the code.
            /// </summary>
            public int Code { get; set; }

            /// <summary>
            /// Returns or sets the name.
            /// </summary>
            [WqlText]
            public string Name { get; set; }

            /// <summary>
            /// Returns the name.
            /// </summary>
            /// <returns>The name.</returns>
            public override string ToString()
            {
                return Name;
            }
        }

        /// <summary>
        /// An object without a text.
        /// </summary>
        public class PlainOwner
        {
            /// <summary>
            /// Returns or sets the name.
            /// </summary>
            public string Name { get; set; }
        }

        /// <summary>
        /// An object whose text is hidden from WQL.
        /// </summary>
        public class HiddenOwner
        {
            /// <summary>
            /// Returns or sets the name.
            /// </summary>
            [WqlText]
            [WqlIgnore]
            public string Name { get; set; }
        }
    }
}
