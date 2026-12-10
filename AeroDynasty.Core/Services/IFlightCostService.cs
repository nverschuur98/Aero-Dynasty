using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.Core;
using System;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// What flying one leg costs - the one place that knows, so the simulation and (later) a route
    /// estimate cannot disagree.
    /// </summary>
    public interface IFlightCostService
    {
        FlightCostBreakdown Calculate(FlightCostInput input, CostEnvironment environment);

        /// <summary>The maintenance part of a leg on its own, as a positive amount.</summary>
        Price GetMaintenanceCost(AircraftModel model, DateTime productionDate, double blockHours, CostEnvironment environment);

        /// <summary>What an airliner's age multiplies its maintenance by; 1.0 = no surcharge.</summary>
        double GetAgeFactor(DateTime productionDate, DateTime date, FlightCostRates rates);

        /// <summary>What a type being out of production multiplies maintenance by; 1.0 = still built.</summary>
        double GetProductionFactor(AircraftModel model, DateTime date, FlightCostRates rates);
    }
}
