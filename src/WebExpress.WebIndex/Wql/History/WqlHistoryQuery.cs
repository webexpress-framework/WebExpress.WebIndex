using System;

namespace WebExpress.WebIndex.Wql.History
{
    /// <summary>
    /// What a condition on former values asks of the history: the attribute, the values it held
    /// or that it changed at all, and optionally the period and the author.
    /// </summary>
    /// <remarks>
    /// The negated operators (<c>was not</c>, <c>was not in</c>) ask the same question as their
    /// counterparts; the statement turns the answer around, so a provider never sees them.
    /// </remarks>
    public sealed class WqlHistoryQuery
    {
        /// <summary>
        /// Gets the name of the attribute, in the casing of the members.
        /// </summary>
        public string Attribute { get; }

        /// <summary>
        /// Gets the type the values of the attribute compare as.
        /// </summary>
        public Type Type { get; }

        /// <summary>
        /// Gets the test of a value, which compares like <c>=</c> and <c>in</c> do; null where
        /// the condition asks whether the attribute changed, whatever its value.
        /// </summary>
        public Func<object, bool> Matches { get; }

        /// <summary>
        /// Gets the begin of the period (UTC, inclusive), or null for the whole past.
        /// </summary>
        public DateTime? From { get; }

        /// <summary>
        /// Gets the end of the period (UTC, exclusive), or null for no end.
        /// </summary>
        public DateTime? Until { get; }

        /// <summary>
        /// Gets the test of the name of the author who set the value or made the change, or null
        /// for any author.
        /// </summary>
        public Func<string, bool> IsAuthor { get; }

        /// <summary>
        /// Gets whether the condition asks for a change and not for a value.
        /// </summary>
        public bool IsChange => Matches is null;

        /// <summary>
        /// Gets whether a period or an author narrows the condition. Without either it is enough
        /// to know which values an item held, not when.
        /// </summary>
        public bool IsNarrowed => From.HasValue || Until.HasValue || IsAuthor is not null;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="attribute">The name of the attribute.</param>
        /// <param name="type">The type the values compare as.</param>
        /// <param name="matches">The test of a value, or null to ask for a change.</param>
        /// <param name="from">The begin of the period (UTC, inclusive), or null.</param>
        /// <param name="until">The end of the period (UTC, exclusive), or null.</param>
        /// <param name="isAuthor">The test of the author, or null.</param>
        public WqlHistoryQuery(string attribute, Type type, Func<object, bool> matches, DateTime? from = null, DateTime? until = null, Func<string, bool> isAuthor = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(attribute);
            ArgumentNullException.ThrowIfNull(type);

            Attribute = attribute;
            Type = type;
            Matches = matches;
            From = from;
            Until = until;
            IsAuthor = isAuthor;
        }

        /// <summary>
        /// Returns whether a moment lies in the period, the question asked of a change.
        /// </summary>
        /// <param name="moment">The moment (UTC).</param>
        /// <returns>True if it lies in the period, or none is given.</returns>
        public bool Contains(DateTime moment)
        {
            return (From is null || moment >= From) && (Until is null || moment < Until);
        }

        /// <summary>
        /// Returns whether a value held from one moment to another was held in the period, the
        /// question asked of a value: one set before the period and replaced within or after it
        /// counts.
        /// </summary>
        /// <param name="start">The moment the value was set (UTC).</param>
        /// <param name="end">The moment it was replaced (UTC, exclusive), or null while it is held.</param>
        /// <returns>True if it was held in the period, or none is given.</returns>
        public bool Overlaps(DateTime start, DateTime? end)
        {
            return (Until is null || start < Until) && (From is null || end is null || end > From);
        }
    }
}
