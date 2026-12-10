using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Services
{
    /// <summary>The one implementation of <see cref="IFlightCostService"/>.</summary>
    public class FlightCostService : IFlightCostService
    {
        // Flat, whatever the airliner or distance, in 1946 money. To be replaced by itemised costs
        // (see context/flight_costs_plan.md).
        private const double _costPerLeg = 1000;

        public Price GetFuelCosts(double distance, AircraftModel model, Price fuelPrice)
        {
            return fuelPrice * (distance * model.FuelConsumptionRate) * -1;
        }

        public Price GetAirlinerCosts(double priceLevel)
        {
            return new Price(_costPerLeg) * -priceLevel;
        }
    }
}
