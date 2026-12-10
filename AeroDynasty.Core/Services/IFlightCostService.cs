using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// What flying one leg costs - the one place that knows, so the simulation and (later) a route
    /// estimate cannot disagree. Costs are negative amounts, the way the statistics store them.
    /// </summary>
    public interface IFlightCostService
    {
        Price GetFuelCosts(double distance, AircraftModel model, Price fuelPrice);

        /// <summary>
        /// Everything a leg costs besides fuel, at the given price level (GlobalModifiers.InflationIndex).
        /// Fuel takes none: its price history already includes inflation.
        /// </summary>
        Price GetAirlinerCosts(double priceLevel);
    }
}
