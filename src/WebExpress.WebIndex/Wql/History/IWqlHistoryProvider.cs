using System;
using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql.History
{
    /// <summary>
    /// Answers the conditions of a statement on former values, such as
    /// <c>Assignee was "Max"</c> or <c>State changed after "2026-01-01"</c>. An item holds its
    /// current values only, so the application that records what an item held registers a
    /// provider; without one a statement that asks for the history is refused.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public interface IWqlHistoryProvider<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns whether the history of an attribute is recorded. A condition on any other
        /// attribute is refused, and a prompt does not offer the operators behind it.
        /// </summary>
        /// <param name="attribute">The name of the attribute, a path written with dots.</param>
        /// <returns>True if conditions on the former values can be answered.</returns>
        bool Supports(string attribute);

        /// <summary>
        /// Finds the items whose history meets a condition. The call is made once per parse, so
        /// a statement that is parsed again reads the history again.
        /// </summary>
        /// <param name="query">What is asked of the history.</param>
        /// <returns>The ids of the items. Ids that no item carries match nothing.</returns>
        /// <exception cref="ArgumentException">
        /// The condition cannot be answered; it is reported as an error of the statement, with
        /// the text of a <see cref="Predicate.WqlPredicateArgumentException"/> if it is one. Any
        /// other exception is a failure of the provider and passed on to the caller as a
        /// <see cref="Predicate.WqlPredicateException"/>.
        /// </exception>
        IEnumerable<Guid> Find(WqlHistoryQuery query);
    }
}
