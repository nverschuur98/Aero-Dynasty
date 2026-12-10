using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The second-hand airliner market: what is offered, how it changes and buying from it. Same contract as
    /// <see cref="IFleetService"/>: a Check changes nothing and returns a readable problem or null, the action
    /// does everything or nothing, and it is called from the UI thread only.
    /// </summary>
    public interface IUsedMarketService
    {
        IReadOnlyList<UsedAircraftListing> GetListings();

        /// <summary>
        /// One month of market life: some listings are sold to others or expire, then the market is topped
        /// up. On an empty market this fills it.
        /// </summary>
        void Refresh();

        /// <summary>Every listing is still offered and the cash covers them together.</summary>
        string CheckPurchase(Airline buyer, IReadOnlyList<UsedAircraftListing> listings);

        /// <summary>Buys them all, delivered at once, and hands back the new airliners.</summary>
        OperationResult<IReadOnlyList<Airliner>> Purchase(Airline buyer, IReadOnlyList<UsedAircraftListing> listings);

        /// <summary>
        /// Buys a basket: its used lines from this market, its new ones through <paramref name="fleet"/>. Both
        /// are checked, and the cash against the two together, before either is bought: all or nothing. Hands back the airliners delivered at once (the used ones).
        /// </summary>
        OperationResult<IReadOnlyList<Airliner>> PlaceOrder(Airline buyer, IReadOnlyList<AircraftOrderLine> lines, IFleetService fleet);
    }
}
