using AeroDynasty.WPF.Views.Shared;
using System.Collections.Generic;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One cabin's bar in the route page's "Market share by cabin" card: the passengers each airline
    /// carried in that cabin on this city pair over the last 12 months, as segments of one stacked bar.
    /// Same "flat view-object built once per refresh" pattern as ClassPricingRow/StatTableRow.
    /// </summary>
    public class CabinShareRow
    {
        /// <summary>e.g. "Economy (Y)".</summary>
        public string Label { get; set; }

        /// <summary>One segment per airline that carried passengers, sized by passengers.</summary>
        public IReadOnlyList<BarSegment> Segments { get; set; }

        /// <summary>False when nobody carried anyone in this cabin yet (the bar is then empty).</summary>
        public bool HasData { get; set; }
    }
}
