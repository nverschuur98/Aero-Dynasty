namespace AeroDynasty.Core.Services
{
    /// <summary>What one flight puts up for sale in one cabin, as far as demand is concerned.</summary>
    public class CabinDemandOffer
    {
        public int Seats { get; }

        /// <summary>How strongly the airline attracts passengers in this cabin, relative to the other flights.</summary>
        public double ReputationScore { get; }

        /// <summary>The part of its share the flight keeps at its fare, 0 to 1 (see Route.GetDemandMultiplier).</summary>
        public double DemandMultiplier { get; }

        public CabinDemandOffer(int seats, double reputationScore, double demandMultiplier)
        {
            Seats = seats;
            ReputationScore = reputationScore;
            DemandMultiplier = demandMultiplier;
        }
    }
}
