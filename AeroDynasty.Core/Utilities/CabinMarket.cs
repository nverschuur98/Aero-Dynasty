using AeroDynasty.Core.Enums;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>One cabin's weekly seats against demand on a route's city pair (see RouteMarketAnalysis.GetCabinMarket).</summary>
    public class CabinMarket
    {
        public CabinClass CabinClass { get; }

        /// <summary>This route's seats; zero when it does not offer the cabin.</summary>
        public int OwnSeats { get; }

        public int CompetitorSeats { get; }

        /// <summary>The cabin's base share of the pair's weekly demand.</summary>
        public double Demand { get; }

        public int TotalSeats => OwnSeats + CompetitorSeats;

        public CabinMarket(CabinClass cabinClass, int ownSeats, int competitorSeats, double demand)
        {
            CabinClass = cabinClass;
            OwnSeats = ownSeats;
            CompetitorSeats = competitorSeats;
            Demand = demand;
        }
    }
}
