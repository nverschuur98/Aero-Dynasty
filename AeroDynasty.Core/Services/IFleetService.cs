using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.RouteModels;
using System;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// An airline's aircraft: what is for sale, what it owns, how busy each one is, and buying more.
    /// Same contract as <see cref="IRouteService"/>: a Check changes nothing and returns a readable
    /// problem or null, the action does everything or nothing, and it is called from the UI thread only.
    /// </summary>
    public interface IFleetService
    {
        IReadOnlyList<AircraftModel> GetModelsOnSale();

        IReadOnlyList<Airliner> GetFleet(Airline airline);

        /// <summary>The owner's airliners that could be put on this route (see IRouteService.CheckAssign).</summary>
        IReadOnlyList<Airliner> GetAssignable(Route route);

        /// <summary>Share of the week the airliner is flying or turning round, 0 to 1, over all routes.</summary>
        double GetWeeklyUtilisation(Airliner airliner);

        /// <summary>What maintaining this airliner costs at today's prices, and why.</summary>
        AirlinerMaintenance GetMaintenance(Airliner airliner);

        /// <summary>The same for an airframe that is not an airliner yet, e.g. one on the used market.</summary>
        AirlinerMaintenance GetMaintenance(AircraftModel model, DateTime productionDate);

        /// <summary>
        /// The order holds something, every line is for new aircraft on sale with a cabin the buyer may
        /// fit, and the cash covers aircraft and fit-out.
        /// </summary>
        string CheckPurchase(Airline buyer, IReadOnlyList<AircraftOrderLine> order);

        /// <summary>Pays the whole order at once and puts the aircraft on the buyer's order list.</summary>
        OperationResult<IReadOnlyList<AircraftOnOrder>> Purchase(Airline buyer, IReadOnlyList<AircraftOrderLine> order);

        /// <summary>Turns every order whose date has come into an airliner. Run daily.</summary>
        void DeliverDue();
    }
}
