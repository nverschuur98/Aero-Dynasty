using AeroDynasty.Core.Enums;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>The one implementation of <see cref="IDemandAllocationEngine"/>.</summary>
    public class DemandAllocationEngine : IDemandAllocationEngine
    {
        // Cabin-class demand cascade. High to low, never reverses - "first class might travel business,
        // and even a lower percentage will travel in economy, the other way round won't exist."
        // Referenced explicitly rather than relying on CabinClass's ordinal/reverse-iteration, so this
        // stays correct even if that enum is reordered.
        private static readonly CabinClass[] _cascadeOrder = { CabinClass.First, CabinClass.Business, CabinClass.PremiumEconomy, CabinClass.Economy };

        // What fraction of a city pair's total daily demand wants each class before any cascading -
        // loosely plausible, not derived from real data. Retune freely.
        // internal so RouteMarketAnalysis can show "estimated demand per cabin" from the very same
        // table the allocation uses, rather than keeping a second copy that could drift.
        internal static readonly Dictionary<CabinClass, double> _classDemandShare = new Dictionary<CabinClass, double>
        {
            { CabinClass.Economy, 0.70 },
            { CabinClass.PremiumEconomy, 0.15 },
            { CabinClass.Business, 0.10 },
            { CabinClass.First, 0.05 },
        };

        public IReadOnlyList<IReadOnlyDictionary<CabinClass, int>> Allocate(int totalDemand, IReadOnlyList<DemandOffer> offers)
        {
            List<Dictionary<CabinClass, int>> passengers = offers.Select(o => new Dictionary<CabinClass, int>()).ToList();

            // Cascade high to low: each class's own base share of the pool, plus whatever the class
            // above it couldn't place (nobody offered it, or it was oversold), split proportionally
            // (not winner-take-all) among the flights that actually offer the class - weighted by how
            // strong each competitor's reputation is.
            double carryOver = 0;

            foreach (CabinClass cabinClass in _cascadeOrder)
            {
                double pool = totalDemand * _classDemandShare[cabinClass] + carryOver;

                List<int> eligible = Enumerable.Range(0, offers.Count)
                    .Where(i => offers[i].Cabins.ContainsKey(cabinClass))
                    .ToList();

                if (eligible.Count == 0)
                {
                    // Nobody offers this class on this city pair today - the whole pool cascades down
                    // rather than being lost, same as an oversold pool would.
                    carryOver = pool;
                    continue;
                }

                double totalScore = eligible.Sum(i => offers[i].Cabins[cabinClass].ReputationScore);
                double totalFilled = 0;

                foreach (int i in eligible)
                {
                    CabinDemandOffer cabin = offers[i].Cabins[cabinClass];
                    double share = totalScore > 0 ? pool * (cabin.ReputationScore / totalScore) : 0;
                    double priceAdjusted = share * cabin.DemandMultiplier;
                    int filled = (int)Math.Min(priceAdjusted, cabin.Seats);

                    totalFilled += filled;
                    passengers[i][cabinClass] = filled;
                }

                // Unfilled/oversold demand within this class (either nobody eligible could take it
                // all, or - after Economy - it's simply lost).
                carryOver = pool - totalFilled;
            }

            return passengers;
        }
    }
}
