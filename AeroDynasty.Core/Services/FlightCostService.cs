using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Services
{
    /// <summary>The one implementation of <see cref="IFlightCostService"/>.</summary>
    public class FlightCostService : IFlightCostService
    {
        // Flat, whatever the airliner or distance, and not indexed to inflation. To be redesigned
        // before the route estimator is built (see context/route_economics_plan.md, Q6).
        private const double _costPerLeg = 1000;

        public Price GetFuelCosts(double distance, AircraftModel model, Price fuelPrice)
        {
            return fuelPrice * (distance * model.FuelConsumptionRate) * -1;
        }

        public Price GetAirlinerCosts()
        {
            return new Price(_costPerLeg) * -1;
        }
    }
}
