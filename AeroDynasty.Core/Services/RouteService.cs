using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The one implementation of <see cref="IRouteService"/>. Stateless: it works on GameData.Routes
    /// and always acts for the airline or route it is given, never for "the player". Loading a save
    /// deliberately does not come through here (see RouteConverter), so older or unusual saves still load.
    /// </summary>
    public class RouteService : IRouteService
    {
        public IReadOnlyList<Route> GetRoutes(Airline airline)
        {
            return GameData.Instance.Routes.Where(r => r.Owner == airline).ToList();
        }

        public RouteStatistics GetNetworkStatistics(Airline airline)
        {
            return RouteStatistics.Aggregate(GetRoutes(airline).Select(r => r.RouteStatistics));
        }

        public string CheckCreate(Airline owner, Airport origin, Airport destination)
        {
            if (owner == null)
                return "A route needs an airline to fly it.";

            if (origin == null || destination == null)
                return "Choose a From and a To airport.";

            if (origin == destination)
                return "A route needs two different airports.";

            if (!origin.IsActive)
                return $"{origin.ICAO} is not open.";

            if (!destination.IsActive)
                return $"{destination.ICAO} is not open.";

            if (RouteMarketAnalysis.IsPairServed(owner, origin, destination))
                return $"You already fly {origin.ICAO} and {destination.ICAO} (in one direction or the other). Open that route from your routes list instead.";

            return null;
        }

        public OperationResult<Route> Create(Airline owner, Airport origin, Airport destination, IReadOnlyList<CabinFare> fares)
        {
            string problem = CheckCreate(owner, origin, destination) ?? CheckFares(owner, fares);

            if (problem != null)
                return OperationResult<Route>.Fail(problem);

            Route route = new Route(origin, destination, owner, new Price(0));
            route.SetTicketPrice(CabinClass.Economy, route.GetTargetTicketPrice(CabinClass.Economy));
            ApplyFares(route, fares);

            GameData.Instance.Routes.Add(route);
            return OperationResult<Route>.Ok(route);
        }

        public void Close(Route route)
        {
            foreach (Airliner airliner in route.AssignedAirliners.ToList())
                route.RemoveAirliner(airliner);

            GameData.Instance.Routes.Remove(route);
        }

        public string CheckAssign(Route route, Airliner airliner)
        {
            if (airliner == null)
                return "Choose an airliner.";

            if (airliner.Owner != route.Owner)
                return "This airliner belongs to another airline.";

            if (route.AssignedAirliners.Contains(airliner))
                return "This airliner is already on this route.";

            return route.GetAirlinerProblem(airliner);
        }

        public OperationResult Assign(Route route, Airliner airliner)
        {
            string problem = CheckAssign(route, airliner);

            if (problem != null)
                return OperationResult.Fail(problem);

            route.AssignAirliner(airliner);
            return OperationResult.Ok();
        }

        public void Unassign(Route route, Airliner airliner)
        {
            route.RemoveAirliner(airliner);
        }

        public string CheckFares(Airline owner, IReadOnlyList<CabinFare> fares)
        {
            if (fares == null)
                return "No fares were given.";

            foreach (CabinFare fare in fares)
            {
                string cabin = fare.CabinClass == CabinClass.PremiumEconomy ? "Premium Economy" : fare.CabinClass.ToString();

                if (fare.Price == null || fare.Price.Amount < 0)
                    return $"The {cabin} price cannot be negative.";

                if (!fare.IsOffered)
                    continue;

                // Economy needs no research.
                if (fare.CabinClass != CabinClass.Economy && !owner.UnlockedCabinClasses.Contains(fare.CabinClass))
                    return $"{cabin} has not been researched yet.";

                if (fare.Price.Amount <= 0)
                    return $"{cabin} needs a ticket price above zero.";
            }

            return null;
        }

        public OperationResult SetFares(Route route, IReadOnlyList<CabinFare> fares)
        {
            string problem = CheckFares(route.Owner, fares);

            if (problem != null)
                return OperationResult.Fail(problem);

            ApplyFares(route, fares);
            return OperationResult.Ok();
        }

        public IReadOnlyList<(DayOfWeek Day, string Reason)> AddRoundTrips(Route route, Airliner airliner, IEnumerable<DayOfWeek> days, TimeSpan departure)
        {
            if (!route.AssignedAirliners.Contains(airliner))
                return days.Distinct().Select(day => (day, "Add this airliner to the route first.")).ToList();

            return route.AddSchedules(airliner, days, departure);
        }

        public void RemoveRoundTrips(Route route, IEnumerable<RouteSchedule> roundTrips)
        {
            foreach (RouteSchedule schedule in roundTrips.ToList())
                route.ScheduledFlights.Remove(schedule);
        }

        /// <summary>Writes already-checked fares onto the route.</summary>
        private static void ApplyFares(Route route, IReadOnlyList<CabinFare> fares)
        {
            foreach (CabinFare fare in fares)
            {
                route.SetTicketPrice(fare.CabinClass, fare.Price);
                route.SetClassEnabled(fare.CabinClass, fare.IsOffered);
            }
        }
    }
}
