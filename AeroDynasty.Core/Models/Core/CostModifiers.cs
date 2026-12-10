using AeroDynasty.Core.Enums;
using System;
using System.Collections.Generic;

namespace AeroDynasty.Core.Models.Core
{
    /// <summary>What Assets/CostData.json loads into: the rates and the historical curve per category.</summary>
    public class CostModifiers
    {
        private readonly IReadOnlyDictionary<CostCategory, HistoricalCurve> _curves;

        public FlightCostRates Rates { get; }

        public CostModifiers(FlightCostRates rates, IReadOnlyDictionary<CostCategory, HistoricalCurve> curves)
        {
            Rates = rates;
            _curves = curves;
        }

        /// <summary>The curve's value on <paramref name="date"/>; 1.0 for a category without a curve.</summary>
        public double GetHistoricalMultiplier(CostCategory category, DateTime date)
        {
            return _curves.TryGetValue(category, out HistoricalCurve curve) ? curve.At(date) : 1.0;
        }
    }
}
