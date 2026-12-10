using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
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
    /// The one implementation of <see cref="IRouteEstimationService"/>. Stateless. It plays one week the
    /// way GameTasks plays each day: every flight on the pair makes an offer (FlightInputs),
    /// DemandAllocationEngine divides each day's passengers per direction, and FlightCostService prices
    /// the estimated airline's own legs. It never asks who the player is.
    /// </summary>
    public class RouteEstimationService : IRouteEstimationService
    {
        // Priced as a large number of passengers and divided, so rounding to cents does not matter.
        private const int _passengerCostSample = 1000;

        private readonly IDemandAllocationEngine _demandEngine = new DemandAllocationEngine();
        private readonly IFlightCostService _flightCosts = new FlightCostService();

        public RouteEstimate EstimateNewRoute(Airline owner, Airport origin, Airport destination, IReadOnlyList<CabinFare> fares,
            AircraftModel model, int roundTripsPerWeek, PairDemand demand = null)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (origin == null) throw new ArgumentNullException(nameof(origin));
            if (destination == null) throw new ArgumentNullException(nameof(destination));
            if (fares == null) throw new ArgumentNullException(nameof(fares));
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (origin == destination) throw new ArgumentException("A route needs two different airports.", nameof(destination));

            CostEnvironment environment = FlightInputs.GetCostEnvironment(GameState.Instance.CurrentDate);

            // What RouteService.Create would give the route: Economy at the market rate, then the fares asked for.
            IReadOnlyList<CabinFare> routeFares = ApplyFares(owner, Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>()
                .Select(cabin => new CabinFare(cabin,
                    Route.GetTargetTicketPrice(origin, destination, cabin, environment.FuelPrice),
                    cabin == CabinClass.Economy))
                .ToList(), fares);

            // A new route starts on Standard
            ServiceLevel serviceLevel = owner.GetServiceLevel(ServiceLevel.StandardId);
            FlightInputs.AirlineStanding standing = FlightInputs.AirlineStanding.Of(owner);

            List<DayOfWeek> departureDays = SpreadOverWeek(roundTripsPerWeek);
            double distance = GeoUtilities.CalculateDistance(origin.Coordinates, destination.Coordinates);
            List<Flight> flights = new List<Flight>();

            foreach (DayOfWeek day in departureDays)
            {
                foreach ((Airport from, Airport to) in new[] { (origin, destination), (destination, origin) })
                {
                    // No departure time to work with, so both legs count as landing on the day they leave.
                    flights.Add(new Flight
                    {
                        From = from,
                        ArrivalDay = day,
                        Fares = routeFares,
                        Offer = FlightInputs.BuildDemandOffer(owner, origin, destination, to, routeFares,
                            cabin => Airliner.GetDefaultSeats(model, cabin), environment.FuelPrice, serviceLevel, standing),
                        ServiceLevel = serviceLevel,
                        IsEstimated = true,
                        Distance = distance,
                        Duration = RouteLeg.GetFlightDuration(from, to, model),
                        Model = model,
                        // Bought today
                        ProductionDate = environment.Date
                    });
                }
            }

            // Everyone already on the pair comes first, as a new route is added after them.
            List<Flight> existing = GetExistingFlights(origin, destination, environment, null, null);

            return Estimate(origin, destination, existing.Concat(flights).ToList(), demand, environment, departureDays);
        }

        public RouteEstimate EstimateFares(Route route, IReadOnlyList<CabinFare> fares, PairDemand demand = null)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            if (fares == null) throw new ArgumentNullException(nameof(fares));

            CostEnvironment environment = FlightInputs.GetCostEnvironment(GameState.Instance.CurrentDate);
            IReadOnlyList<CabinFare> routeFares = ApplyFares(route.Owner, FlightInputs.GetFares(route), fares);

            List<Flight> flights = GetExistingFlights(route.Origin, route.Destination, environment, route, routeFares);

            return Estimate(route.Origin, route.Destination, flights, demand, environment, new List<DayOfWeek>());
        }

        /// <summary>
        /// The fares a route would end up with: <paramref name="changes"/> laid over
        /// <paramref name="current"/>. A cabin the airline has not researched cannot be offered
        /// (Route.SetClassEnabled refuses it).
        /// </summary>
        private static IReadOnlyList<CabinFare> ApplyFares(Airline owner, IReadOnlyList<CabinFare> current, IReadOnlyList<CabinFare> changes)
        {
            return current.Select(fare =>
            {
                CabinFare change = changes.LastOrDefault(c => c.CabinClass == fare.CabinClass);

                if (change == null)
                    return fare;

                bool unlocked = change.CabinClass == CabinClass.Economy || owner.UnlockedCabinClasses.Contains(change.CabinClass);

                return new CabinFare(change.CabinClass, change.Price, change.IsOffered && unlocked);
            }).ToList();
        }

        /// <summary>
        /// Every leg any airline flies between the two airports, both directions and whichever way round
        /// the route was opened, in the order the simulation offers them. The legs of
        /// <paramref name="estimated"/> are marked as the ones to report and use
        /// <paramref name="estimatedFares"/>; everyone else's use what they charge today.
        /// </summary>
        private static List<Flight> GetExistingFlights(Airport a, Airport b, CostEnvironment environment,
            Route estimated, IReadOnlyList<CabinFare> estimatedFares)
        {
            List<Flight> flights = new List<Flight>();

            foreach (Route route in GameData.Instance.Routes)
            {
                bool samePair = (route.Origin == a && route.Destination == b) || (route.Origin == b && route.Destination == a);

                if (!samePair)
                    continue;

                bool isEstimated = route == estimated;
                IReadOnlyList<CabinFare> fares = isEstimated ? estimatedFares : FlightInputs.GetFares(route);
                ServiceLevel serviceLevel = route.ServiceLevel;
                FlightInputs.AirlineStanding standing = FlightInputs.AirlineStanding.Of(route.Owner);

                foreach (RouteSchedule schedule in route.ScheduledFlights)
                {
                    foreach (RouteLeg leg in new[] { schedule.Outbound, schedule.Inbound })
                    {
                        Airliner airliner = leg.AssignedAirliner;

                        flights.Add(new Flight
                        {
                            From = leg.Origin,
                            ArrivalDay = leg.ArrivalDay,
                            Fares = fares,
                            Offer = FlightInputs.BuildDemandOffer(route.Owner, route.Origin, route.Destination,
                                leg.Destination, fares, airliner.GetSeats, environment.FuelPrice, serviceLevel, standing),
                            ServiceLevel = serviceLevel,
                            IsEstimated = isEstimated,
                            Distance = route.Distance,
                            Duration = leg.FlightDuration,
                            Model = airliner.Model,
                            ProductionDate = airliner.ProductionDate
                        });
                    }
                }
            }

            return flights;
        }

        /// <summary>Divides each day's demand per direction and totals what the estimated legs got.</summary>
        private RouteEstimate Estimate(Airport a, Airport b, IReadOnlyList<Flight> flights, PairDemand demand,
            CostEnvironment environment, IReadOnlyList<DayOfWeek> departureDays)
        {
            if (demand == null)
                demand = RouteMarketAnalysis.GetPairDemand(a, b);
            else if (!demand.IsFor(a, b))
                throw new ArgumentException("The demand given is for another city pair.", nameof(demand));

            CabinClass[] cabins = Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>().ToArray();
            Dictionary<CabinClass, int> passengers = cabins.ToDictionary(cabin => cabin, cabin => 0);
            Dictionary<CabinClass, int> seats = cabins.ToDictionary(cabin => cabin, cabin => 0);
            Price ticketIncome = new Price(0);
            FlightCostBreakdown costs = new FlightCostBreakdown();

            // For break-even: what the legs cost empty, and the fares weighted by the seats they sell.
            Price emptyCosts = new Price(0);
            double seatFares = 0;
            Price passengerCosts = new Price(0);
            Dictionary<CabinClass, int> nobody = new Dictionary<CabinClass, int>();
            Flight sample = null;

            foreach (Airport from in new[] { a, b })
            {
                foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                {
                    List<Flight> today = flights.Where(f => f.From == from && f.ArrivalDay == day).ToList();

                    // Nothing of the estimated airline's to report
                    if (!today.Any(f => f.IsEstimated))
                        continue;

                    IReadOnlyList<IReadOnlyDictionary<CabinClass, int>> allocated =
                        _demandEngine.Allocate(demand.GetPassengers(from, day), today.Select(f => f.Offer).ToList());

                    for (int i = 0; i < today.Count; i++)
                    {
                        Flight flight = today[i];

                        if (!flight.IsEstimated)
                            continue;

                        foreach (KeyValuePair<CabinClass, int> boarded in allocated[i])
                        {
                            Price fare = flight.Fares.First(f => f.CabinClass == boarded.Key).Price;
                            int cabinSeats = flight.Offer.Cabins[boarded.Key].Seats;

                            passengers[boarded.Key] += boarded.Value;
                            seats[boarded.Key] += cabinSeats;
                            ticketIncome += boarded.Value * fare;
                            seatFares += cabinSeats * fare.Amount;
                        }

                        FlightCostBreakdown legCosts = GetCosts(flight, allocated[i], environment);

                        foreach (CostCategory category in Enum.GetValues(typeof(CostCategory)))
                            costs[category] = costs[category] + legCosts[category];

                        Price empty = GetCosts(flight, nobody, environment).Total;
                        emptyCosts += empty;
                        passengerCosts += legCosts.Total - empty;
                        sample = flight;
                    }
                }
            }

            // What a passenger costs, in the mix of cabins that boarded. With nobody aboard there is no
            // mix, so price a batch of Economy passengers instead.
            int carried = passengers.Values.Sum();
            double costPerPassenger = 0;

            if (carried > 0)
                costPerPassenger = passengerCosts.Amount / carried;
            else if (sample != null)
            {
                Dictionary<CabinClass, int> batch = new Dictionary<CabinClass, int> { { CabinClass.Economy, _passengerCostSample } };
                costPerPassenger = (GetCosts(sample, batch, environment).Total - GetCosts(sample, nobody, environment).Total).Amount
                    / _passengerCostSample;
            }

            return new RouteEstimate(passengers, seats, ticketIncome, costs,
                GetBreakEven(passengers.Values.Sum(), seats.Values.Sum(), ticketIncome, seatFares, emptyCosts, costPerPassenger),
                departureDays);
        }

        private FlightCostBreakdown GetCosts(Flight flight, IReadOnlyDictionary<CabinClass, int> passengers, CostEnvironment environment)
        {
            return _flightCosts.Calculate(
                FlightInputs.BuildCostInput(flight.Distance, flight.Duration, flight.Model, flight.ProductionDate,
                    flight.ServiceLevel, passengers, environment.Rates),
                environment);
        }

        // Costs are negative, so what a passenger leaves over is the fare plus their cost.
        private static double GetBreakEven(int passengers, int seats, Price ticketIncome, double seatFares,
            Price emptyCosts, double costPerPassenger)
        {
            if (seats == 0)
                return emptyCosts.Amount < 0 ? double.PositiveInfinity : 0;

            // The average fare of the passengers carried, or of the seats on sale if nobody boarded.
            double yield = passengers > 0 ? ticketIncome.Amount / passengers : seatFares / seats;
            double margin = yield + costPerPassenger;

            return margin > 0 ? -emptyCosts.Amount / margin / seats * 100 : double.PositiveInfinity;
        }

        /// <summary>The departure days of that many round trips, spread evenly from Monday.</summary>
        private static List<DayOfWeek> SpreadOverWeek(int roundTripsPerWeek)
        {
            // Monday = 0 in the spread, 1 in DayOfWeek.
            return Enumerable.Range(0, Math.Max(0, roundTripsPerWeek))
                .Select(i => (DayOfWeek)((i * 7 / roundTripsPerWeek + 1) % 7))
                .ToList();
        }

        /// <summary>One leg of the week being played, existing or proposed.</summary>
        private class Flight
        {
            public Airport From;
            public DayOfWeek ArrivalDay;
            public IReadOnlyList<CabinFare> Fares;
            public DemandOffer Offer;
            public bool IsEstimated;

            // What its cost depends on
            public double Distance;
            public TimeSpan Duration;
            public AircraftModel Model;
            public DateTime ProductionDate;
            public ServiceLevel ServiceLevel;
        }
    }
}
