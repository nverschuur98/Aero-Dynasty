using AeroDynasty.Core.Models.AirportModels;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>One place an airline could fly to from an origin (see RouteMarketAnalysis.GetDestinations).</summary>
    public class DestinationCandidate
    {
        public Airport Airport { get; }
        public double DistanceKm { get; }

        /// <summary>Passengers per week, all cabins, both directions together.</summary>
        public double WeeklyDemand { get; }

        /// <summary>How many other airlines fly the pair, in either direction.</summary>
        public int Rivals { get; }

        /// <summary>The airline asking already flies the pair.</summary>
        public bool IsServed { get; }

        public DestinationCandidate(Airport airport, double distanceKm, double weeklyDemand, int rivals, bool isServed)
        {
            Airport = airport;
            DistanceKm = distanceKm;
            WeeklyDemand = weeklyDemand;
            Rivals = rivals;
            IsServed = isServed;
        }
    }
}
