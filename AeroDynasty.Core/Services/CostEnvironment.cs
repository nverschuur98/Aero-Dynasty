using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The world as flight costs see it on one day. Taken once per simulated day and never changed, so
    /// every leg of that day pays the same prices and the parallel route groups can share it.
    /// </summary>
    public class CostEnvironment
    {
        private readonly double _priceLevel;
        private readonly IReadOnlyDictionary<CostCategory, double> _historicalMultipliers;

        public DateTime Date { get; }

        /// <summary>A copy: the world's fuel price moves while the day's flights are being worked out.</summary>
        public Price FuelPrice { get; }

        /// <summary>The base amounts, in 1946 money: multiply by <see cref="GetFactor"/>.</summary>
        public FlightCostRates Rates { get; }

        public CostEnvironment(DateTime date, Price fuelPrice, double priceLevel, CostModifiers modifiers)
        {
            Date = date;
            FuelPrice = new Price(fuelPrice.Amount, fuelPrice.Currency, fuelPrice.Decimals);
            _priceLevel = priceLevel;
            Rates = modifiers.Rates;
            _historicalMultipliers = Enum.GetValues(typeof(CostCategory)).Cast<CostCategory>()
                .ToDictionary(category => category, category => modifiers.GetHistoricalMultiplier(category, date));
        }

        /// <summary>
        /// What a category's base amount (1946 money) is multiplied by today: the price level times the
        /// category's historical curve. The one place the difficulty setting will come in. Fuel gets
        /// neither: its price history already includes both.
        /// </summary>
        public double GetFactor(CostCategory category)
        {
            return category == CostCategory.Fuel ? 1.0 : _priceLevel * _historicalMultipliers[category];
        }

        /// <summary>One line for the game log. Invariant culture, so decimals can't be read as separators.</summary>
        public override string ToString()
        {
            string curves = string.Join(", ", _historicalMultipliers
                .Where(m => m.Key != CostCategory.Fuel && m.Key != CostCategory.Unitemised)
                .Select(m => FormattableString.Invariant($"{m.Key} {m.Value:0.###}")));

            return FormattableString.Invariant(
                $"{Date:yyyy-MM-dd}: fuel price {FuelPrice.Amount:0.####}, price level {_priceLevel:0.###}, historical: {curves}");
        }
    }
}
