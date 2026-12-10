using System;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>One way to order the routes overview: a label for the dropdown and how to compare two rows.</summary>
    public class RouteSortOption
    {
        public string Label { get; }

        /// <summary>Negative when the first row should come first.</summary>
        public Comparison<RouteRowViewModel> Compare { get; }

        public RouteSortOption(string label, Comparison<RouteRowViewModel> compare)
        {
            Label = label;
            Compare = compare;
        }

        public override string ToString() => Label;
    }
}
