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

        // How hard price weighs against reputation when passengers choose between flights, per cabin.
        // At 3, a 3-star airline needs to be about 16% cheaper than a 5-star one to take half. The
        // front cabins care less about price. Chosen by the user (context/route_economics_plan.md).
        private static readonly Dictionary<CabinClass, double> _priceSensitivity = new Dictionary<CabinClass, double>
        {
            { CabinClass.Economy, 3.0 },
            { CabinClass.PremiumEconomy, 2.5 },
            { CabinClass.Business, 1.5 },
            { CabinClass.First, 1.0 },
        };

        // Absorbs floating point noise, so 33.333.. three times counts as 100 passengers and not 99.
        private const double _wholeTolerance = 1e-9;

        public IReadOnlyList<IReadOnlyDictionary<CabinClass, int>> Allocate(int totalDemand, IReadOnlyList<DemandOffer> offers)
        {
            List<Dictionary<CabinClass, int>> passengers = offers.Select(o => new Dictionary<CabinClass, int>()).ToList();

            // Cascade high to low: each class's own base share of the pool, plus whatever the class
            // above it couldn't place (nobody offered it, or it was oversold), split proportionally
            // (not winner-take-all) among the flights that actually offer the class - weighted by each
            // flight's pull: the airline's reputation, and its fare against the market rate. Flights
            // with the same fare and reputation pull the same, so an airline alone on a pair is not
            // affected by the weighting, and every extra flight adds its full pull.
            // A flight that fills up does not pass its overflow to the others in the same cabin.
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

                double sensitivity = _priceSensitivity[cabinClass];
                List<double> pulls = eligible
                    .Select(i => offers[i].Cabins[cabinClass])
                    .Select(c => c.ReputationScore * Math.Pow(c.PriceRatio, sensitivity))
                    .ToList();
                double totalPull = pulls.Sum();

                // What each flight would take if passengers came in fractions.
                List<double> wanted = eligible.Select((offer, n) =>
                {
                    CabinDemandOffer cabin = offers[offer].Cabins[cabinClass];
                    double share = totalPull > 0 ? pool * (pulls[n] / totalPull) : 0;
                    return Math.Min(share * cabin.DemandMultiplier, cabin.Seats);
                }).ToList();

                int[] filled = ToWholePassengers(wanted);

                for (int n = 0; n < eligible.Count; n++)
                    passengers[eligible[n]][cabinClass] = filled[n];

                // Unfilled/oversold demand within this class (either nobody eligible could take it
                // all, or - after Economy - it's simply lost).
                carryOver = pool - filled.Sum();
            }

            return passengers;
        }

        /// <summary>
        /// Largest remainder: everyone gets the whole part of what they wanted, and the passengers the
        /// fractions add up to go one each to the largest fractions (the earlier flight on a tie). So
        /// at most a fraction of one passenger per cabin is left over, however many flights share it.
        /// A flight with a fraction left is below its seat count, so one more always fits.
        /// </summary>
        private static int[] ToWholePassengers(IReadOnlyList<double> wanted)
        {
            int[] whole = wanted.Select(w => (int)Math.Floor(w + _wholeTolerance)).ToArray();
            int leftOver = (int)Math.Floor(wanted.Sum() + _wholeTolerance) - whole.Sum();

            foreach (int n in Enumerable.Range(0, wanted.Count).OrderByDescending(n => wanted[n] - whole[n]).Take(leftOver))
                whole[n]++;

            return whole;
        }
    }
}
