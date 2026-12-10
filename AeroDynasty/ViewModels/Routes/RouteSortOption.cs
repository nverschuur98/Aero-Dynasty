using System;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One way to order the routes overview, picked from the "Sort by" box or by clicking a column heading.
    /// </summary>
    public class RouteSortOption
    {
        public string Label { get; }

        /// <summary>The sort key of the column this sorts; null when no column shows it.</summary>
        public string Key { get; }

        /// <summary>What a row is sorted on; null for a row without the figure, which goes last.</summary>
        public Func<RouteRowViewModel, IComparable> Value { get; }

        /// <summary>The direction it starts in: figures highest first, names A to Z.</summary>
        public bool DescendingFirst { get; }

        public RouteSortOption(string label, string key, Func<RouteRowViewModel, IComparable> value, bool descendingFirst = true)
        {
            Label = label;
            Key = key;
            Value = value;
            DescendingFirst = descendingFirst;
        }

        public override string ToString() => Label;
    }
}
