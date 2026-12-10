namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// One cabin's line in the planner's footer: what adding the chosen round trips does to your seats,
    /// and how everyone's seats then compare with demand.
    /// </summary>
    public class PlannerImpactRow
    {
        public string Code { get; set; }

        /// <summary>Your seats now to after, e.g. "1,560 to 3,120".</summary>
        public string YourSeatsText { get; set; }

        /// <summary>The change, e.g. "+1,560". Empty when nothing is being added.</summary>
        public string DeltaText { get; set; }

        /// <summary>Everyone's seats after against demand, e.g. "4,520 vs 2,100".</summary>
        public string AllSeatsText { get; set; }
    }
}
