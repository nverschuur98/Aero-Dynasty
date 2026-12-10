using AeroDynasty.Core.Models.RouteModels;
using System.Collections.Generic;

namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// A group of already-scheduled round trips of the selected airliner that share one departure time,
    /// shown as a single line ("Mon - Fri, 08:00, ...") with one Remove, instead of one row per day.
    /// </summary>
    public class PlannerPattern
    {
        public string DaysText { get; set; }
        public string TimeText { get; set; }

        /// <summary>The legs of one round trip, e.g. "EHAM 08:00 to EGCR 09:05, back 09:35 to 10:40".</summary>
        public string LegsText { get; set; }

        /// <summary>Every round trip in the group (one per weekday); Remove deletes them all.</summary>
        public IReadOnlyList<RouteSchedule> Schedules { get; set; }
    }
}
