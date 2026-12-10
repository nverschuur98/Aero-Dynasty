using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The one implementation of <see cref="IHubService"/>. Stateless: it works on GameData and always
    /// acts for the airline it is given, never for "the player".
    /// </summary>
    public class HubService : IHubService
    {
        public IReadOnlyList<Airport> GetCandidates(Country homeNation, DateTime date, bool homeNationOnly)
        {
            // Judged by the period itself, not Airport.IsActive: during new-game setup the game clock is
            // not at the start year yet, so IsActive reflects whatever date the last session left behind.
            IEnumerable<Airport> candidates = GameData.Instance.Airports
                .Where(a => date >= a.StartDate && date < a.EndDate);

            if (homeNationOnly && homeNation != null)
            {
                // Same date problem: Airport.Country is the game clock's world, so ask which areas
                // belonged to the nation on the date itself (known_bugs #40).
                HashSet<Area> homeAreas = AreaChangeManager.GetAreasOfNationOn(homeNation, date);
                candidates = candidates.Where(a => homeAreas.Contains(a.Area));
            }

            return candidates.ToList();
        }

        public string CheckEstablish(Airline airline, Airport airport)
        {
            if (airline == null)
                return "A hub needs an airline.";

            if (airport == null)
                return "Choose an airport for the hub.";

            if (!airport.IsActive)
                return $"{airport.Name} is not open.";

            if (airline.Hubs.Any(h => h.Airport == airport))
                return $"{airport.Name} is already a hub of {airline.Name}.";

            return null;
        }

        public OperationResult Establish(Airline airline, Airport airport, DateTime since)
        {
            string problem = CheckEstablish(airline, airport);

            if (problem != null)
                return OperationResult.Fail(problem);

            airline.Hubs.Add(new AirlineHub(airport, since));

            return OperationResult.Ok();
        }
    }
}
