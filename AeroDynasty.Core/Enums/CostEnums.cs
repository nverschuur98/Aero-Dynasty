namespace AeroDynasty.Core.Enums
{
    /// <summary>
    /// What a cost is for (see context/flight_costs_plan.md). Saves will store the breakdown by
    /// position, so only append - never reorder or remove.
    /// </summary>
    public enum CostCategory
    {
        Fuel,
        FlightCrew,
        CabinCrew,
        Maintenance,
        AirportFees,
        NavigationFees,
        PassengerHandling,
        Catering,

        /// <summary>A cost that is not split up: the flat per-leg charge until the items above replace it.</summary>
        Unitemised,

        /// <summary>Storing an idle aircraft. Never part of a flight.</summary>
        Preservation
    }
}
