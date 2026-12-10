using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using System;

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

        // The takeoff weight NavigationUnitRate is quoted for. Navigation charges grow with the square
        // root of the weight, so a 200 tonne aircraft pays twice what a 50 tonne one does, not four times.
        private const double _navigationReferenceTonnes = 50;

        public FlightCostBreakdown Calculate(FlightCostInput input, CostEnvironment environment)
        {
            FlightCostBreakdown costs = new FlightCostBreakdown();

            costs[CostCategory.Fuel] = environment.FuelPrice * (input.Distance * input.Model.FuelConsumptionRate)
                * -environment.GetFactor(CostCategory.Fuel);

            // One leg is one departure. Each rate is multiplied once by everything else, because Price
            // rounds to cents on every operation.
            FlightCostRates rates = environment.Rates;
            double tonnes = input.Model.MaximumTakeoffWeight / 1000.0;

            costs[CostCategory.AirportFees] = rates.AirportPerTonne
                * (tonnes * -environment.GetFactor(CostCategory.AirportFees));
            costs[CostCategory.NavigationFees] = rates.NavigationUnitRate
                * (input.Distance / 100 * Math.Sqrt(tonnes / _navigationReferenceTonnes) * -environment.GetFactor(CostCategory.NavigationFees));
            costs[CostCategory.PassengerHandling] = rates.HandlingPerPassenger
                * (input.Passengers * -environment.GetFactor(CostCategory.PassengerHandling));
            costs[CostCategory.Catering] = rates.CateringPerPassenger
                * (input.Passengers * -environment.GetFactor(CostCategory.Catering));

            // Stands in for crew and maintenance until those are itemised too
            costs[CostCategory.Unitemised] = new Price(_costPerLeg) * -environment.GetFactor(CostCategory.Unitemised);

            return costs;
        }
    }
}
