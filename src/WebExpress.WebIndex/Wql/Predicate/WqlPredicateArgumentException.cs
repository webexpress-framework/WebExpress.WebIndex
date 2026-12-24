using System;
using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql.Predicate
{
    /// <summary>
    /// Thrown by a predicate that refuses its arguments and says why, such as an unknown link
    /// type. The message becomes the error of the statement in place of the general one.
    /// </summary>
    public class WqlPredicateArgumentException : ArgumentException
    {
        /// <summary>
        /// Gets the i18n key of the message, or the message itself.
        /// </summary>
        public string MessageKey { get; }

        /// <summary>
        /// Gets the values the placeholders of the message stand for.
        /// </summary>
        public IReadOnlyList<object> Arguments { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="messageKey">The i18n key of the message, or the message itself.</param>
        /// <param name="arguments">The values its placeholders stand for.</param>
        public WqlPredicateArgumentException(string messageKey, params object[] arguments)
            : base(messageKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(messageKey);

            MessageKey = messageKey;
            Arguments = arguments ?? [];
        }
    }
}
