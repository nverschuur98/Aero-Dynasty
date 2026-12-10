using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>How well the seats on a city pair line up with the demand for them.</summary>
    public enum SupplyLevel
    {
        /// <summary>No demand is recorded for this city pair (and cabin) at all.</summary>
        NoDemand,
        Undersupplied,
        Balanced,
        Oversupplied
    }

    /// <summary>
    /// Read-only market figures for one route's city pair, for the route planner, the price popup and
    /// the route page: how many seats each cabin has per week (yours and everyone else's), how much
    /// demand there is, and who carries the passengers. Stateless - it only reads GameData and never
    /// changes anything, and registers no simulation task.
    ///
    /// Every figure here is for the city pair in BOTH directions together, which is how a round trip
    /// works (each scheduled round trip is one outbound and one inbound leg): seats count both legs,
    /// demand counts both directions' RouteDemand.
    ///
    /// A competitor's route counts as the same market whichever way round it was created
    /// (EHAM-EGCR or EGCR-EHAM), because its legs fly both directions and the simulation pools legs by
    /// origin/destination pair, not by the route's own orientation. Route.GetMarketShare uses the same
    /// test.
    /// </summary>
    public static class RouteMarketAnalysis
    {
        /// <summary>Total seats above this multiple of demand = <see cref="SupplyLevel.Oversupplied"/>.</summary>
        public const double OversuppliedRatio = 1.5;

        /// <summary>Total seats below this multiple of demand = <see cref="SupplyLevel.Undersupplied"/>.</summary>
        public const double UndersuppliedRatio = 0.5;

        /// <summary>Filling percentage below this = <see cref="RouteIssues.LowLoad"/>.</summary>
        public const double LowLoadPercentage = 60;

        /// <summary>Filling percentage from which a route counts as well filled.</summary>
        public const double GoodLoadPercentage = 75;

        private static bool IsSameMarket(Route a, Route b)
        {
            return (a.Origin == b.Origin && a.Destination == b.Destination)
                || (a.Origin == b.Destination && a.Destination == b.Origin);
        }

        /// <summary>Other airlines' routes on the same city pair.</summary>
        public static IReadOnlyList<Route> GetCompetitorRoutes(Route route)
        {
            return GameData.Instance.Routes
                .Where(r => r != route && r.Owner != route.Owner && IsSameMarket(r, route))
                .ToList();
        }

        /// <summary>
        /// Seats per week in one cabin on a route, both directions: every scheduled round trip flies
        /// two legs. Zero when the route doesn't offer that cabin.
        /// </summary>
        public static int GetWeeklySeats(Route route, CabinClass cabinClass)
        {
            if (!route.IsClassEnabled(cabinClass))
                return 0;

            return route.ScheduledFlights.Sum(s => 2 * s.AssignedAirliner.GetSeats(cabinClass));
        }

        /// <summary>Seats per week in one cabin, summed over every competing airline's route.</summary>
        public static int GetCompetitorWeeklySeats(Route route, CabinClass cabinClass)
        {
            return GetCompetitorRoutes(route).Sum(r => GetWeeklySeats(r, cabinClass));
        }

        /// <summary>
        /// Passengers per week wanting to travel this city pair, all cabins, both directions - the sum
        /// of the seven daily RouteDemand values for each direction. Scans RouteDemands once, so call
        /// it once per refresh and reuse the result for each cabin.
        /// </summary>
        public static double GetWeeklyTotalDemand(Route route)
        {
            double total = 0;
            List<RouteDemand> demands = GameData.Instance.RouteDemands;

            if (demands == null)
                return 0;

            lock (demands)
            {
                foreach (RouteDemand demand in demands)
                {
                    if (demand == null)
                        continue;

                    bool forward = demand.Origin == route.Origin && demand.Destination == route.Destination;
                    bool backward = demand.Origin == route.Destination && demand.Destination == route.Origin;

                    if (!forward && !backward)
                        continue;

                    foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                        total += demand[day];
                }
            }

            return total;
        }

        /// <summary>
        /// The demand between two airports per direction and weekday, for the route estimate. Reads the
        /// whole demand table: for many destinations of one origin use <see cref="GetPairDemandsFrom"/>.
        /// </summary>
        public static PairDemand GetPairDemand(Airport a, Airport b)
        {
            RouteDemand outbound = null;
            RouteDemand inbound = null;
            List<RouteDemand> demands = GameData.Instance.RouteDemands;

            if (demands != null)
            {
                lock (demands)
                {
                    foreach (RouteDemand demand in demands)
                    {
                        if (demand == null)
                            continue;

                        // The first entry of a direction, as the daily simulation takes it.
                        if (outbound == null && demand.Origin == a && demand.Destination == b)
                            outbound = demand;
                        else if (inbound == null && demand.Origin == b && demand.Destination == a)
                            inbound = demand;
                    }
                }
            }

            return new PairDemand(a, b, outbound, inbound);
        }

        /// <summary>
        /// <see cref="GetPairDemand"/> between <paramref name="origin"/> and every airport it has demand
        /// with, from ONE pass over RouteDemands.
        /// </summary>
        public static Dictionary<Airport, PairDemand> GetPairDemandsFrom(Airport origin)
        {
            Dictionary<Airport, RouteDemand> outbound = new Dictionary<Airport, RouteDemand>();
            Dictionary<Airport, RouteDemand> inbound = new Dictionary<Airport, RouteDemand>();
            List<RouteDemand> demands = GameData.Instance.RouteDemands;

            if (demands != null && origin != null)
            {
                lock (demands)
                {
                    foreach (RouteDemand demand in demands)
                    {
                        if (demand == null || demand.Origin == null || demand.Destination == null)
                            continue;

                        if (demand.Origin == origin && !outbound.ContainsKey(demand.Destination))
                            outbound[demand.Destination] = demand;
                        else if (demand.Destination == origin && !inbound.ContainsKey(demand.Origin))
                            inbound[demand.Origin] = demand;
                    }
                }
            }

            return outbound.Keys.Union(inbound.Keys).ToDictionary(other => other, other =>
            {
                outbound.TryGetValue(other, out RouteDemand there);
                inbound.TryGetValue(other, out RouteDemand back);

                return new PairDemand(origin, other, there, back);
            });
        }

        /// <summary>
        /// Weekly demand (all cabins, both directions together) between <paramref name="origin"/> and every
        /// other airport it has any demand with, from ONE pass over RouteDemands - what a destination
        /// ranking needs, instead of one full scan per candidate.
        /// </summary>
        public static Dictionary<Airport, double> GetWeeklyDemandFrom(Airport origin)
        {
            Dictionary<Airport, double> result = new Dictionary<Airport, double>();
            List<RouteDemand> demands = GameData.Instance.RouteDemands;

            if (demands == null || origin == null)
                return result;

            lock (demands)
            {
                foreach (RouteDemand demand in demands)
                {
                    if (demand == null)
                        continue;

                    Airport other;
                    if (demand.Origin == origin)
                        other = demand.Destination;
                    else if (demand.Destination == origin)
                        other = demand.Origin;
                    else
                        continue;

                    if (other == null)
                        continue;

                    double week = 0;
                    foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                        week += demand[day];

                    result.TryGetValue(other, out double sofar);
                    result[other] = sofar + week;
                }
            }

            return result;
        }

        /// <summary>
        /// <see cref="GetWeeklyTotalDemand(Route)"/> for many routes at once, from ONE pass over
        /// RouteDemands (it only keeps the pairs these routes need, the same idea as the daily
        /// simulation's neededKeys) - so a list of routes doesn't scan the whole demand table per route.
        /// </summary>
        public static Dictionary<Route, double> GetWeeklyTotalDemand(IEnumerable<Route> routes)
        {
            List<Route> routeList = routes.Where(r => r?.Origin != null && r.Destination != null).ToList();
            Dictionary<Route, double> result = routeList.ToDictionary(r => r, r => 0.0);

            // Unordered pair -> the routes that sit on it (both directions' demand count for each).
            Dictionary<(Airport, Airport), List<Route>> byPair = new Dictionary<(Airport, Airport), List<Route>>();
            foreach (Route route in routeList)
            {
                foreach ((Airport, Airport) key in new[] { (route.Origin, route.Destination), (route.Destination, route.Origin) })
                {
                    if (!byPair.TryGetValue(key, out List<Route> list))
                        byPair[key] = list = new List<Route>();

                    list.Add(route);
                }
            }

            List<RouteDemand> demands = GameData.Instance.RouteDemands;

            if (demands == null || byPair.Count == 0)
                return result;

            lock (demands)
            {
                foreach (RouteDemand demand in demands)
                {
                    if (demand == null || demand.Origin == null || demand.Destination == null)
                        continue;

                    if (!byPair.TryGetValue((demand.Origin, demand.Destination), out List<Route> onPair))
                        continue;

                    double week = 0;
                    foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                        week += demand[day];

                    foreach (Route route in onPair)
                        result[route] += week;
                }
            }

            return result;
        }

        /// <summary>
        /// For every airport that has a rival route to or from <paramref name="origin"/>: how many other
        /// airlines fly the pair (either direction). One pass over GameData.Routes.
        /// </summary>
        public static Dictionary<Airport, int> GetRivalCountsFrom(Airport origin, Airline owner)
        {
            return GameData.Instance.Routes
                .Where(r => r.Owner != owner && (r.Origin == origin || r.Destination == origin))
                .GroupBy(r => r.Origin == origin ? r.Destination : r.Origin)
                .ToDictionary(g => g.Key, g => g.Select(r => r.Owner).Distinct().Count());
        }

        /// <summary>
        /// Every open airport with demand to or from <paramref name="origin"/>, most demand first - what
        /// choosing a new route starts from. Reads the whole demand table once per call (over a million
        /// entries), so keep the result rather than asking again; a caller that goes through many
        /// origins (a competitor airline) should measure that before adding any caching.
        /// </summary>
        public static IReadOnlyList<DestinationCandidate> GetDestinations(Airline airline, Airport origin)
        {
            if (origin == null)
                return new List<DestinationCandidate>();

            Dictionary<Airport, int> rivals = GetRivalCountsFrom(origin, airline);

            HashSet<Airport> served = new HashSet<Airport>(GameData.Instance.Routes
                .Where(r => r.Owner == airline && (r.Origin == origin || r.Destination == origin))
                .Select(r => r.Origin == origin ? r.Destination : r.Origin));

            return GetWeeklyDemandFrom(origin)
                .Where(demand => demand.Key != origin && demand.Key.IsActive)
                .OrderByDescending(demand => demand.Value)
                .Select(demand =>
                {
                    rivals.TryGetValue(demand.Key, out int rivalCount);

                    return new DestinationCandidate(demand.Key,
                        GeoUtilities.CalculateDistance(origin.Coordinates, demand.Key.Coordinates),
                        demand.Value, rivalCount, served.Contains(demand.Key));
                })
                .ToList();
        }

        /// <summary>
        /// Seats against demand for every cabin on a route's city pair. <paramref name="weeklyDemand"/>
        /// comes from <see cref="GetWeeklyTotalDemand(Route)"/>.
        /// </summary>
        public static IReadOnlyList<CabinMarket> GetCabinMarket(Route route, double weeklyDemand)
        {
            IReadOnlyList<Route> competitors = GetCompetitorRoutes(route);

            return Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>()
                .Select(cabin => new CabinMarket(cabin,
                    GetWeeklySeats(route, cabin),
                    competitors.Sum(r => GetWeeklySeats(r, cabin)),
                    GetWeeklyBaseDemand(weeklyDemand, cabin)))
                .ToList();
        }

        /// <summary>
        /// The issues that show in the route's own figures: no round trips, losing money, low load.
        /// Cheap enough for every simulated day. <paramref name="statistics"/> is
        /// <c>route.RouteStatistics</c>, passed in because it is rebuilt on every read.
        /// </summary>
        public static RouteIssues GetPerformanceIssues(Route route, RouteStatistics statistics)
        {
            if (route.ScheduledFlights.Count == 0)
                return RouteIssues.NoRoundTrips;

            RouteIssues issues = RouteIssues.None;

            if (statistics.EstimateBalanceLast30Days() < 0)
                issues |= RouteIssues.LosingMoney;

            // NaN (no seats flown yet) compares false.
            if (statistics.RecentMonths.FillingPercentage < LowLoadPercentage)
                issues |= RouteIssues.LowLoad;

            return issues;
        }

        /// <summary>Whether any cabin the route sells has far more seats, across all airlines, than demand.</summary>
        public static bool IsOversupplied(Route route, double weeklyDemand)
        {
            return GetCabinMarket(route, weeklyDemand).Any(m => route.IsClassEnabled(m.CabinClass)
                && m.TotalSeats > 0
                && GetSupplyLevel(m.TotalSeats, m.Demand) == SupplyLevel.Oversupplied);
        }

        /// <summary>Everything wrong with a route: what an airline reviewing its network looks at.</summary>
        public static RouteIssues GetRouteIssues(Route route, double weeklyDemand)
        {
            RouteIssues issues = GetPerformanceIssues(route, route.RouteStatistics);

            if (issues != RouteIssues.NoRoundTrips && IsOversupplied(route, weeklyDemand))
                issues |= RouteIssues.SeatsAboveDemand;

            return issues;
        }

        /// <summary>Whether this airline already flies between the two airports, in either direction.</summary>
        public static bool IsPairServed(Airline owner, Airport a, Airport b)
        {
            return GameData.Instance.Routes.Any(r => r.Owner == owner
                && ((r.Origin == a && r.Destination == b) || (r.Origin == b && r.Destination == a)));
        }

        /// <summary>
        /// A cabin's base share of <paramref name="weeklyTotalDemand"/>, using the same share table the
        /// simulation starts each day's demand from. "Base" because the simulation also cascades
        /// demand nobody could take in a higher cabin down into the next one; that is deliberately not
        /// modelled here.
        /// </summary>
        public static double GetWeeklyBaseDemand(double weeklyTotalDemand, CabinClass cabinClass)
        {
            return weeklyTotalDemand * DemandAllocationEngine._classDemandShare[cabinClass];
        }

        /// <summary>Compares total seats (everyone's) with demand; see the ratio constants.</summary>
        public static SupplyLevel GetSupplyLevel(double totalSeats, double demand)
        {
            if (demand <= 0)
                return SupplyLevel.NoDemand;

            double ratio = totalSeats / demand;

            if (ratio > OversuppliedRatio)
                return SupplyLevel.Oversupplied;

            if (ratio < UndersuppliedRatio)
                return SupplyLevel.Undersupplied;

            return SupplyLevel.Balanced;
        }

        /// <summary>
        /// Passengers carried in one cabin over a period, per airline, on this city pair: the route's
        /// own owner first, then each competitor (their routes summed), biggest first. Feeds the
        /// market-share-by-cabin bars.
        /// </summary>
        public static IReadOnlyList<(Airline Airline, int Passengers)> GetPassengersByAirline(
            Route route, Func<RouteStatistics, RouteStatisticsPeriod> period, CabinClass cabinClass)
        {
            List<(Airline Airline, int Passengers)> result = new List<(Airline Airline, int Passengers)>
            {
                (route.Owner, period(route.RouteStatistics).ByClass[cabinClass].Passengers)
            };

            result.AddRange(GetCompetitorRoutes(route)
                .GroupBy(r => r.Owner)
                .Select(g => (g.Key, g.Sum(r => period(r.RouteStatistics).ByClass[cabinClass].Passengers)))
                .OrderByDescending(x => x.Item2));

            return result;
        }
    }
}
