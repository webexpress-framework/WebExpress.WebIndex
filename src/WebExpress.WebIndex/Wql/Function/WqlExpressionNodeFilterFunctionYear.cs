using System;
using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql.Function
{
    /// <summary>
    /// WQL function that returns the year of the current date, optionally offset.
    /// Usage: <c>attribute = year()</c> or <c>attribute = year(-1)</c>. A missing or
    /// non-numeric offset counts as no shift; an offset beyond the range of an integer has no
    /// year and yields null.
    /// </summary>
    /// <typeparam name="TIndexItem">The type of the index item.</typeparam>
    public class WqlExpressionNodeFilterFunctionYear<TIndexItem> : WqlExpressionNodeFilterFunctionScalar<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the type of the computed value.
        /// </summary>
        public override Type ReturnType => typeof(double?);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlExpressionNodeFilterFunctionYear()
            : base("year", 0, 1)
        {
        }

        /// <summary>
        /// Computes the year of the current date, shifted by the offset in years.
        /// </summary>
        /// <param name="arguments">The optional offset in years.</param>
        /// <returns>The year as a double value, or null if the offset is out of range.</returns>
        protected override object Evaluate(IReadOnlyList<object> arguments)
        {
            return Compute(ToNumber(Argument(arguments, 0)));
        }

        /// <summary>
        /// Returns whether a constant offset has a year.
        /// </summary>
        /// <param name="arguments">The optional offset in years.</param>
        /// <returns>True if the offset lies within the range of an integer, otherwise false.</returns>
        protected internal override bool Accepts(IReadOnlyList<object> arguments)
        {
            return Compute(ToNumber(Argument(arguments, 0))).HasValue;
        }

        /// <summary>
        /// Computes the year of the current date shifted by an offset, rounded to whole years
        /// as an integer conversion rounds.
        /// </summary>
        /// <param name="offset">The offset in years, or null for none.</param>
        /// <returns>The year, or null if the offset is out of range.</returns>
        private static double? Compute(double? offset)
        {
            var year = DateTime.Now.Year;

            if (!offset.HasValue)
            {
                return year;
            }

            var years = Math.Round(offset.Value);

            // the negated test also refuses NaN
            if (!(years >= int.MinValue && years <= int.MaxValue))
            {
                return null;
            }

            return year + years;
        }
    }
}
