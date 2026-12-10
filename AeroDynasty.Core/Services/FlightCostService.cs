using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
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

            // Crew are paid and maintenance builds up by the block hour: flying plus taxiing
            double blockHours = input.FlightDuration.TotalHours + rates.GroundHours;

            costs[CostCategory.FlightCrew] = rates.FlightCrewHourly
                * (input.Model.FlightCrew * blockHours * -environment.GetFactor(CostCategory.FlightCrew));
            costs[CostCategory.CabinCrew] = rates.CabinCrewHourly
                * (input.CabinCrew * blockHours * -environment.GetFactor(CostCategory.CabinCrew));
            costs[CostCategory.Maintenance] = rates.MaintenancePerTonneHour
                * (tonnes * blockHours
                    * rates.MaintenanceEngineFactor[input.Model.EngineType]
                    * GetAgeFactor(input.ProductionDate, environment.Date, rates)
                    * GetProductionFactor(input.Model, environment.Date, rates)
                    * -environment.GetFactor(CostCategory.Maintenance));
            costs[CostCategory.AirportFees] = rates.AirportPerTonne
                * (tonnes * -environment.GetFactor(CostCategory.AirportFees));
            costs[CostCategory.NavigationFees] = rates.NavigationUnitRate
                * (input.Distance / 100 * Math.Sqrt(tonnes / _navigationReferenceTonnes) * -environment.GetFactor(CostCategory.NavigationFees));
            costs[CostCategory.PassengerHandling] = rates.HandlingPerPassenger
                * (input.Passengers * -environment.GetFactor(CostCategory.PassengerHandling));
            costs[CostCategory.Catering] = rates.CateringPerPassenger
                * (input.Passengers * -environment.GetFactor(CostCategory.Catering));

            return costs;
        }

        // 1.0 while the airliner is in its first MaintenanceAgeFreeYears years; every year it enters
        // after those adds MaintenanceAgePerYear, up to the cap.
        private static double GetAgeFactor(DateTime productionDate, DateTime date, FlightCostRates rates)
        {
            // Completed years, so the step falls on the airliner's own birthday
            int age = date.Year - productionDate.Year;
            if (date < productionDate.AddYears(age))
                age--;

            int surchargedYears = Math.Max(0, age - rates.MaintenanceAgeFreeYears + 1);

            return Math.Min(rates.MaintenanceAgeCap, 1.0 + surchargedYears * rates.MaintenanceAgePerYear);
        }

        // Parts get dearer once the type is no longer built, however new this particular airliner is
        private static double GetProductionFactor(AircraftModel model, DateTime date, FlightCostRates rates)
        {
            return date.Year > model.ProductionEndYear ? rates.OutOfProductionFactor : 1.0;
        }
    }
}
