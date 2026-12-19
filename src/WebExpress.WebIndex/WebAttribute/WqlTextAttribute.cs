using System;

namespace WebExpress.WebIndex.WebAttribute
{
    /// <summary>
    /// Marks the property an object compares as when a WQL path ends in the object, usually the
    /// one its <c>ToString</c> returns. A condition on a reference then needs no path into it:
    /// <c>Workspace ~ 'inv'</c> compares <c>Workspace.Name</c>, as does an ordering by
    /// <c>Workspace</c>. The comparison reads the property itself, not <c>ToString</c>, so that
    /// a query provider such as Entity Framework can translate it.
    /// </summary>
    /// <remarks>
    /// A type has at most one such property; where several are marked, the first one declared
    /// counts. A property also marked with <see cref="WqlIgnoreAttribute"/> does not count. The
    /// mark is followed one step only: a marked property that is itself an object compares as
    /// that object, without following its mark.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public class WqlTextAttribute : Attribute
    {
    }
}
