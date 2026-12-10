using AeroDynasty.Core.Enums;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>One flight competing for the passengers of one direction on one day.</summary>
    public class DemandOffer
    {
        /// <summary>
        /// Only the cabins the flight actually sells: offered by the route and with seats on the
        /// airliner. A cabin that is not in here gets no passengers and no result.
        /// </summary>
        public IReadOnlyDictionary<CabinClass, CabinDemandOffer> Cabins { get; }

        public DemandOffer(IReadOnlyDictionary<CabinClass, CabinDemandOffer> cabins)
        {
            Cabins = cabins;
        }
    }
}
