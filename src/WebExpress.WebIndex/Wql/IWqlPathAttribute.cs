using System.Collections.Generic;

namespace WebExpress.WebIndex.Wql
{
    /// <summary>
    /// A registered attribute whose value is an object a statement may reach into with a
    /// path, as into a property of the item: <c>Manufacturer.Description</c>, where
    /// <c>Manufacturer</c> is the registered attribute and <c>Description</c> a member of the
    /// object it names. The attribute decides what its members are and answers each path
    /// with an attribute of its own, which may again be a path attribute, so a path may be
    /// of any length (<c>Manufacturer.Supplier.Name</c>).
    /// </summary>
    /// <remarks>
    /// The parser asks the attribute when a name is neither a property of the item nor a
    /// registered attribute and begins with the name of a path attribute followed by a dot.
    /// The attribute the path answers stands for the whole path: its name is the path as the
    /// statement writes it, its type decides the operators, and if it resolves its conditions
    /// itself (<see cref="IWqlResolvedAttribute{TIndexItem}"/>), it does so for the path.
    /// </remarks>
    /// <typeparam name="TIndexItem">The type of the items the statement filters.</typeparam>
    public interface IWqlPathAttribute<TIndexItem> : IWqlAttribute<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the names a path may continue with after this attribute and a dot, which
        /// a prompt offers.
        /// </summary>
        IEnumerable<string> Members { get; }

        /// <summary>
        /// Returns the attribute of a path into the object.
        /// </summary>
        /// <param name="path">The path after this attribute and its dot, of one segment or
        /// more separated by dots, as the statement writes it.</param>
        /// <returns>The attribute of the whole path, or null when the path names no member.</returns>
        IWqlAttribute<TIndexItem> Member(string path);
    }
}
