using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>What one leg costs, per category. Negative amounts, the way the statistics store them.</summary>
    public class FlightCostBreakdown
    {
        private readonly Dictionary<CostCategory, Price> _costs = new Dictionary<CostCategory, Price>();

        /// <summary>Zero for a category this leg has no cost in.</summary>
        public Price this[CostCategory category]
        {
            get => _costs.TryGetValue(category, out Price cost) ? cost : new Price(0);
            internal set => _costs[category] = value;
        }

        public Price Total => _costs.Values.Aggregate(new Price(0), (sum, cost) => sum + cost);
    }
}
