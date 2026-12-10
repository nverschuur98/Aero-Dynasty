using System;
using AeroDynasty.Core.Models.RouteModels;

namespace AeroDynasty.ViewModels.Airports
{
    /// <summary>
    /// One row of the airport page's demand table: how many passengers a day want to fly to that airport,
    /// and - when the player flies the pair - their market share there.
    /// </summary>
    public class DemandRowViewModel
    {
        public RouteDemand Demand { get; }

        public string Name => Demand.Destination.Name;
        public string CountryName => Demand.Destination.Country?.Name;
        public string DemandText => Demand.BaseDemand.ToString("N0");

        /// <summary>The player flies this pair, so there is a share to show.</summary>
        public bool HasShare { get; }

        /// <summary>Same meaning as "Market share" on the route page; a dash when the player does not fly here.</summary>
        public string ShareText { get; }

        /// <summary>0 to 100, the width of the thin bar under the share.</summary>
        public double ShareBarWidth { get; }

        public DemandRowViewModel(RouteDemand demand, Route playerRoute)
        {
            Demand = demand;
            HasShare = playerRoute != null;

            double share = playerRoute?.GetMarketShare(s => s.RecentMonths) ?? 0;
            ShareText = HasShare ? $"{share:N0}%" : "–";
            ShareBarWidth = Math.Max(0, Math.Min(100, share));
        }
    }
}
