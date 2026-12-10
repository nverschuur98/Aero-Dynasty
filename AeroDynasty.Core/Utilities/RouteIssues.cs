using System;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>What is wrong with a route (see RouteMarketAnalysis.GetRouteIssues).</summary>
    [Flags]
    public enum RouteIssues
    {
        None = 0,

        /// <summary>Nothing is scheduled. Never combined with the others.</summary>
        NoRoundTrips = 1,

        /// <summary>Negative balance over roughly the last 30 days.</summary>
        LosingMoney = 2,

        /// <summary>Filling percentage below RouteMarketAnalysis.LowLoadPercentage.</summary>
        LowLoad = 4,

        /// <summary>In a cabin the route sells, everyone's seats together are far above demand.</summary>
        SeatsAboveDemand = 8
    }
}
