using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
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
    /// Puts together what DemandAllocationEngine and FlightCostService are given for a flight. Shared by
    /// the daily simulation and the route estimate, so the two cannot disagree about who is offering
    /// what, or what a leg costs. Reads only; takes plain values rather than a Route or an Airliner
    /// where it can, so it also describes flights that do not exist yet.
    /// </summary>
    internal static class FlightInputs
    {
        /// <summary>The cost environment of <paramref name="date"/>, from the world as it is now.</summary>
        internal static CostEnvironment GetCostEnvironment(DateTime date)
        {
            return new CostEnvironment(date, GameData.Instance.GlobalModifiers.CurrentFuelPrice,
                GameData.Instance.GlobalModifiers.InflationIndex, GameData.Instance.CostModifiers);
        }

        /// <summary>What a route charges per cabin today, and which cabins it sells.</summary>
        internal static IReadOnlyList<CabinFare> GetFares(Route route)
        {
            return Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>()
                .Select(cabin => new CabinFare(cabin, route.GetTicketPrice(cabin), route.IsClassEnabled(cabin)))
                .ToList();
        }

        /// <summary>
        /// What one flight puts up for sale: every cabin its route offers and its airliner has seats for.
        /// </summary>
        /// <param name="routeOrigin">The route's own ends, which the market rate is worked out between.</param>
        /// <param name="flightDestination">Where this particular flight is going (either end).</param>
        /// <param name="getSeats">Seats per cabin on the aircraft flying it.</param>
        /// <param name="fuelPrice">The day's fuel price, for the market rate.</param>
        internal static DemandOffer BuildDemandOffer(Airline owner, Airport routeOrigin, Airport routeDestination,
            Airport flightDestination, IReadOnlyList<CabinFare> fares, Func<CabinClass, int> getSeats, Price fuelPrice)
        {
            Dictionary<CabinClass, CabinDemandOffer> cabins = new Dictionary<CabinClass, CabinDemandOffer>();

            // Effective overall reputation is the earned value minus the "outdated technology"
            // drag (see ResearchManager.GetOutdatedTechDrag), so
            // falling behind on expected-date research actually costs demand share here.
            double overall = Math.Max(0.0, owner.OverallReputation.Value - ResearchManager.GetOutdatedTechDrag(owner));

            foreach (CabinFare cabinFare in fares)
            {
                CabinClass cabinClass = cabinFare.CabinClass;
                int seats = getSeats(cabinClass);

                if (!cabinFare.IsOffered || seats <= 0)
                    continue;

                // Specific to this class as well as overall, so a carrier can't dominate a class
                // purely on general prestige or vice versa.
                double classReputation = owner.GetReputation(cabinClass).Value;
                double score = Math.Sqrt(overall * overall + classReputation * classReputation);

                // The market rate is the same whichever way round the route was opened; how sharply
                // overpricing bites depends on where this particular flight is going.
                Price fare = cabinFare.Price;
                Price marketRate = Route.GetTargetTicketPrice(routeOrigin, routeDestination, cabinClass, fuelPrice);
                double priceRatio = fare.Amount > 0 ? marketRate.Amount / fare.Amount : 0;

                cabins[cabinClass] = new CabinDemandOffer(seats, score, priceRatio,
                    Route.GetDemandMultiplierAtRate(marketRate, fare, flightDestination));
            }

            return new DemandOffer(cabins);
        }

        /// <summary>What one leg's cost depends on, with the model's own cabin crew aboard.</summary>
        internal static FlightCostInput BuildCostInput(double distance, TimeSpan flightDuration, AircraftModel model,
            DateTime productionDate, int passengers)
        {
            return new FlightCostInput(distance, flightDuration, model, productionDate, model.CabinCrew, passengers);
        }
    }
}
