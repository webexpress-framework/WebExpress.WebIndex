using System;
using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql.Function
{
    /// <summary>
    /// WQL function that returns the current date, optionally shifted by a number of days.
    /// Usage: <c>attribute = day()</c> or <c>attribute = day(-3)</c>. A missing or non-numeric
    /// offset counts as no shift; an offset that leaves the calendar yields null, as
    /// <c>dateadd</c> does.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public class WqlExpressionNodeFilterFunctionDay<TIndexItem> : WqlExpressionNodeFilterFunctionScalar<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the type of the computed value.
        /// </summary>
        public override Type ReturnType => typeof(DateTime?);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlExpressionNodeFilterFunctionDay()
            : base("day", 0, 1)
        {
        }

        /// <summary>
        /// Computes the current date, shifted by the offset in days.
        /// </summary>
        /// <param name="arguments">The optional offset in days.</param>
        /// <returns>The date at midnight, or null if the offset leaves the calendar.</returns>
        protected override object Evaluate(IReadOnlyList<object> arguments)
        {
            return Shift(ToNumber(Argument(arguments, 0)));
        }

        /// <summary>
        /// Returns whether a constant offset stays within the calendar.
        /// </summary>
        /// <param name="arguments">The optional offset in days.</param>
        /// <returns>True if the shifted date exists, otherwise false.</returns>
        protected internal override bool Accepts(IReadOnlyList<object> arguments)
        {
            return Shift(ToNumber(Argument(arguments, 0))).HasValue;
        }

        /// <summary>
        /// Shifts the current date by an offset in days.
        /// </summary>
        /// <param name="offset">The offset in days, or null for none.</param>
        /// <returns>The shifted date, or null if it leaves the calendar.</returns>
        private static DateTime? Shift(double? offset)
        {
            try
            {
                return DateTime.Today.AddDays(offset ?? 0);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
