using System;
using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql.Predicate
{
    /// <summary>
    /// A text predicate defined by a delegate, for a registration that needs no class of its own.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public sealed class WqlTextPredicate<TIndexItem> : IWqlTextPredicate<TIndexItem>
        where TIndexItem : IIndexItem
    {
        private readonly Func<IReadOnlyList<object>, WqlTextHits<TIndexItem>> _bindText;

        /// <summary>
        /// Gets the name the predicate is called by.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="name">The name the predicate is called by.</param>
        /// <param name="bindText">Binds the arguments of a call to its hits.</param>
        public WqlTextPredicate(string name, Func<IReadOnlyList<object>, WqlTextHits<TIndexItem>> bindText)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(bindText);

            Name = name;
            _bindText = bindText;
        }

        /// <summary>
        /// Binds the arguments of a call to its hits.
        /// </summary>
        /// <param name="arguments">The values of the call's arguments.</param>
        /// <returns>The hits.</returns>
        public WqlTextHits<TIndexItem> BindText(IReadOnlyList<object> arguments)
        {
            return _bindText(arguments);
        }
    }
}
