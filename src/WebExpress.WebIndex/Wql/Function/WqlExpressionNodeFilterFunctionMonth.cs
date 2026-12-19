using System;
using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql.Function
{
    /// <summary>
    /// WQL function that returns the month of the current date, optionally offset.
    /// Usage: <c>attribute = month()</c> or <c>attribute = month(-1)</c>. A missing or
    /// non-numeric offset counts as no shift; an offset that leaves the calendar yields null,
    /// as <c>dateadd</c> does.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public class WqlExpressionNodeFilterFunctionMonth<TIndexItem> : WqlExpressionNodeFilterFunctionScalar<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the type of the computed value.
        /// </summary>
        public override Type ReturnType => typeof(double?);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlExpressionNodeFilterFunctionMonth()
            : base("month", 0, 1)
        {
        }

        /// <summary>
        /// Computes the month of the current date, shifted by the offset in months.
        /// </summary>
        /// <param name="arguments">The optional offset in months.</param>
        /// <returns>The month as a double value, or null if the offset leaves the calendar.</returns>
        protected override object Evaluate(IReadOnlyList<object> arguments)
        {
            return (double?)Shift(ToNumber(Argument(arguments, 0)))?.Month;
        }

        /// <summary>
        /// Returns whether a constant offset stays within the calendar.
        /// </summary>
        /// <param name="arguments">The optional offset in months.</param>
        /// <returns>True if the shifted date exists, otherwise false.</returns>
        protected internal override bool Accepts(IReadOnlyList<object> arguments)
        {
            return Shift(ToNumber(Argument(arguments, 0))).HasValue;
        }

        /// <summary>
        /// Shifts the current date by an offset, rounded to whole months as an integer
        /// conversion rounds.
        /// </summary>
        /// <param name="offset">The offset in months, or null for none.</param>
        /// <returns>The shifted date, or null if it leaves the calendar.</returns>
        private static DateTime? Shift(double? offset)
        {
            return offset.HasValue
                ? WqlDateUnits.Add(DateTime.Now, WqlDateUnit.Month, Math.Round(offset.Value))
                : DateTime.Now;
        }
    }
}
