using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The one implementation of <see cref="IFlightCostService"/>. Pure: no GameData, no clock -
    /// everything it needs arrives in its arguments.
    /// </summary>
    public class FlightCostService : IFlightCostService
    {
        // Flat, whatever the airliner or distance, in 1946 money. To be replaced by itemised costs
        // (see context/flight_costs_plan.md).
        private const double _costPerLeg = 1000;

        public FlightCostBreakdown Calculate(FlightCostInput input, CostEnvironment environment)
        {
            FlightCostBreakdown costs = new FlightCostBreakdown();

            costs[CostCategory.Fuel] = environment.FuelPrice * (input.Distance * input.Model.FuelConsumptionRate)
                * -environment.GetFactor(CostCategory.Fuel);
            costs[CostCategory.Unitemised] = new Price(_costPerLeg) * -environment.GetFactor(CostCategory.Unitemised);

            return costs;
        }
    }
}
