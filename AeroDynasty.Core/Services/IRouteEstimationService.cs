using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// What a route would carry and earn in a week, worked out with the simulation's own demand and cost
    /// maths and against everyone already flying the pair. Read only: nothing is added to GameData and
    /// no money or statistics change.
    ///
    /// For competitor airlines only - the player is deliberately not shown estimates, so no view or view
    /// model may use this (context/route_economics_plan.md). It is exact; an airline that should
    /// misjudge has to add its own error.
    /// </summary>
    public interface IRouteEstimationService
    {
        /// <summary>
        /// A route that does not exist yet, flown by newly delivered aircraft of one model, its round
        /// trips spread evenly over the week. Fares follow RouteService.Create: a cabin not in
        /// <paramref name="fares"/> is sold only if it is Economy, at the market rate.
        /// Does not check that the model can fly the pair (Route.GetAirlinerProblem does).
        /// </summary>
        /// <param name="demand">The pair's demand if already looked up; null to look it up here.</param>
        RouteEstimate EstimateNewRoute(Airline owner, Airport origin, Airport destination, IReadOnlyList<CabinFare> fares,
            AircraftModel model, int roundTripsPerWeek, PairDemand demand = null);

        /// <summary>
        /// An existing route on its current schedule at other fares; a cabin not in
        /// <paramref name="fares"/> stays as the route has it.
        /// </summary>
        /// <param name="demand">The pair's demand if already looked up; null to look it up here.</param>
        RouteEstimate EstimateFares(Route route, IReadOnlyList<CabinFare> fares, PairDemand demand = null);
    }
}
