namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// One cabin's tile in the planner's "Seat configuration" row: the letter, the name and how many
    /// seats the selected airliner has there. A cabin the airline hasn't researched is shown, but locked.
    /// </summary>
    public class PlannerCabinTile
    {
        public string Code { get; set; }
        public string Name { get; set; }

        /// <summary>The seat count, "-" for a cabin the airliner has no seats in, "locked" for an unresearched cabin.</summary>
        public string SeatsText { get; set; }

        public bool IsLocked { get; set; }

        /// <summary>The airliner actually has seats in this cabin.</summary>
        public bool HasSeats { get; set; }
    }
}
