namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// What flying one leg costs - the one place that knows, so the simulation and (later) a route
    /// estimate cannot disagree.
    /// </summary>
    public interface IFlightCostService
    {
        FlightCostBreakdown Calculate(FlightCostInput input, CostEnvironment environment);
    }
}
