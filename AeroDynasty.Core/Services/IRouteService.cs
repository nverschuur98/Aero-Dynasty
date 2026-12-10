using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using System;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// Everything an airline can do with its routes. The player's screens and (later) competitor
    /// airlines both go through here, so they play by the same rules.
    ///
    /// A Check method changes nothing and returns the problem as a sentence the player could read, or
    /// null. The matching action runs that check itself and either does everything or nothing.
    /// Call from the UI thread only: these change collections the screens are bound to.
    /// </summary>
    public interface IRouteService
    {
        IReadOnlyList<Route> GetRoutes(Airline airline);

        /// <summary>The combined result of all the airline's routes.</summary>
        RouteStatistics GetNetworkStatistics(Airline airline);

        /// <summary>Both airports open and different, and the airline does not fly the pair yet in either direction.</summary>
        string CheckCreate(Airline owner, Airport origin, Airport destination);

        /// <summary>
        /// Opens a route. A cabin left out of <paramref name="fares"/> starts at the market rate:
        /// Economy offered, the others not.
        /// </summary>
        OperationResult<Route> Create(Airline owner, Airport origin, Airport destination, IReadOnlyList<CabinFare> fares);

        /// <summary>Takes every airliner (and its round trips) off the route and removes the route.</summary>
        void Close(Route route);

        /// <summary>The airliner is the route owner's, not on the route yet, and able to fly it.</summary>
        string CheckAssign(Route route, Airliner airliner);

        OperationResult Assign(Route route, Airliner airliner);

        /// <summary>Takes the airliner off the route, along with its round trips on it.</summary>
        void Unassign(Route route, Airliner airliner);

        /// <summary>An offered cabin has to be researched and priced above zero; no price may be negative.</summary>
        string CheckFares(Airline owner, IReadOnlyList<CabinFare> fares);

        OperationResult SetFares(Route route, IReadOnlyList<CabinFare> fares);

        /// <summary>
        /// Schedules the same departure time on several days, all or nothing (see Route.AddSchedules).
        /// The airliner must be on the route. Returns the days that failed with the reason each did; an
        /// empty list means all of them were added.
        /// </summary>
        IReadOnlyList<(DayOfWeek Day, string Reason)> AddRoundTrips(Route route, Airliner airliner, IEnumerable<DayOfWeek> days, TimeSpan departure);

        void RemoveRoundTrips(Route route, IEnumerable<RouteSchedule> roundTrips);
    }
}
