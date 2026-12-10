using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using System;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The world as flight costs see it on one day. Taken once per simulated day and never changed, so
    /// every leg of that day pays the same prices and the parallel route groups can share it.
    /// </summary>
    public class CostEnvironment
    {
        private readonly double _priceLevel;

        public DateTime Date { get; }

        /// <summary>A copy: the world's fuel price moves while the day's flights are being worked out.</summary>
        public Price FuelPrice { get; }

        public CostEnvironment(DateTime date, Price fuelPrice, double priceLevel)
        {
            Date = date;
            FuelPrice = new Price(fuelPrice.Amount, fuelPrice.Currency);
            _priceLevel = priceLevel;
        }

        /// <summary>
        /// What a category's base amount (1946 money) is multiplied by today. The one place the
        /// historical curves and the difficulty setting will come in. Fuel gets no price level: its
        /// price history already includes inflation.
        /// </summary>
        public double GetFactor(CostCategory category)
        {
            return category == CostCategory.Fuel ? 1.0 : _priceLevel;
        }
    }
}
