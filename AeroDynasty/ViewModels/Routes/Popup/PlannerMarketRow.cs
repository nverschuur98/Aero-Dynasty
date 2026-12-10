namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// One cabin's line in the planner's "Seats per week" card: your seats, the competitors' seats
    /// and the base demand, all for the city pair in both directions.
    /// </summary>
    public class PlannerMarketRow
    {
        public string Code { get; set; }
        public string YourSeats { get; set; }
        public string CompetitorSeats { get; set; }
        public string Demand { get; set; }
    }
}
