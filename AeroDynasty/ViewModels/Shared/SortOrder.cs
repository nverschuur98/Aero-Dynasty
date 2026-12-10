using System;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>How the sortable tables compare two cells.</summary>
    public static class SortOrder
    {
        /// <summary>
        /// Negative when <paramref name="a"/> comes first. Null means the row has no such figure (a
        /// freighter has no seats, a new route no load), which goes last whichever way the column is sorted.
        /// </summary>
        public static int Compare(IComparable a, IComparable b, bool descending)
        {
            if (a == null || b == null)
                return (a == null).CompareTo(b == null);

            int result = a.CompareTo(b);
            return descending ? -result : result;
        }
    }
}
