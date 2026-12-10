using System;
using System.Collections.Generic;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Models.AirlineModels
{
    /// <summary>
    /// The set of company-level P&amp;L history lines for one airline - the lines that have no
    /// per-route home (research spend now; staff, loans, leasing, etc. later). Each line is a
    /// <see cref="HistorySeries"/> keyed by a stable string. Route-derived money (ticket income, fuel,
    /// airliner costs) is deliberately NOT duplicated here - the Finance page aggregates that straight
    /// from RouteStatistics. See AeroDynasty.AI/context/technology_plan.md.
    /// </summary>
    public class AirlineFinances
    {
        /// <summary>Well-known line key. The only one populated in v1.</summary>
        public const string ResearchCosts = "ResearchCosts";

        private readonly Dictionary<string, HistorySeries> _series = new Dictionary<string, HistorySeries>();

        /// <summary>Live view of every tracked line, keyed by name - for the save converter and the Finance page.</summary>
        public IReadOnlyDictionary<string, HistorySeries> Series => _series;

        /// <summary>The series for <paramref name="key"/>, creating an empty one on first access.</summary>
        public HistorySeries GetOrAdd(string key)
        {
            if (!_series.TryGetValue(key, out HistorySeries series))
            {
                series = new HistorySeries();
                _series[key] = series;
            }

            return series;
        }

        public HistorySeries this[string key] => GetOrAdd(key);

        /// <summary>
        /// Rolls every line's month/year buckets. Not needed in v1 (writes self-roll via
        /// <see cref="HistorySeries.Add"/>); kept for a future per-tick caller.
        /// </summary>
        public void Roll(DateTime currentDate)
        {
            foreach (HistorySeries series in _series.Values)
                series.Roll(currentDate);
        }
    }
}
