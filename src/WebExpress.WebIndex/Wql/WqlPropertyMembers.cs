using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using WebExpress.WebIndex.WebAttribute;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// Decides which properties a WQL property path may pass through. The parser that accepts
    /// a path, the expression that reads it and the prompt that suggests it answer from these
    /// rules, so that nothing is offered or accepted that cannot be executed.
    /// </summary>
    /// <remarks>
    /// A nullable value stands for its value: a path continues on the underlying type, so the
    /// members of the wrapper itself (<c>HasValue</c>, <c>Value</c>) are no step of a path. An
    /// indexer needs an argument a path cannot give, so it is no step either.
    /// </remarks>
    public static class WqlPropertyMembers
    {
        /// <summary>
        /// Returns the properties a path may name on a type, without those excluded through
        /// <see cref="WqlIgnoreAttribute"/>.
        /// </summary>
        /// <param name="type">The type the path has reached.</param>
        /// <returns>The eligible properties.</returns>
        public static IEnumerable<PropertyInfo> Of(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);

            return Candidates(type).Where(x => !IsIgnored(x));
        }

        /// <summary>
        /// Finds the property a path segment names, ignoring case. A property excluded through
        /// <see cref="WqlIgnoreAttribute"/> is found, so that the caller can say why it is refused.
        /// </summary>
        /// <param name="type">The type the path has reached.</param>
        /// <param name="name">The segment.</param>
        /// <returns>The property, or null if the segment names no eligible property.</returns>
        internal static PropertyInfo Find(Type type, string name)
        {
            return Candidates(type).FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Returns the property an object of a type compares as when a path ends in it: the
        /// first property marked with <see cref="WqlTextAttribute"/> that WQL admits.
        /// </summary>
        /// <param name="type">The type the path has reached.</param>
        /// <returns>The property, or null when the type marks none (a value compares as itself).</returns>
        public static PropertyInfo TextOf(Type type)
        {
            if (type is null || !type.IsClass || type == typeof(string))
            {
                return null;
            }

            return Of(type).FirstOrDefault(x => x.GetCustomAttribute<WqlTextAttribute>() is not null);
        }

        /// <summary>
        /// Returns whether a property is excluded from WQL.
        /// </summary>
        /// <param name="property">The property.</param>
        /// <returns>True if the property is excluded, otherwise false.</returns>
        internal static bool IsIgnored(PropertyInfo property)
        {
            return property.GetCustomAttribute<WqlIgnoreAttribute>() is not null;
        }

        /// <summary>
        /// Returns the public instance properties of a type, or of the type a nullable value
        /// wraps, that take no index argument.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The properties.</returns>
        private static IEnumerable<PropertyInfo> Candidates(Type type)
        {
            return (Nullable.GetUnderlyingType(type) ?? type)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(x => x.GetIndexParameters().Length == 0);
        }
    }
}
