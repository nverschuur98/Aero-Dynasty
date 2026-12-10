using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.Core
{
    public class AreaChange
    {
        public Area Area { get; private set; }
        public Country Country { get; private set; }
        public DateTime ChangeDate { get; private set; }
        public bool IgnoreWar { get; private set; }

        public AreaChange(Area area, Country country, DateTime changedate, bool ignoreWar)
        {
            Area = area;
            Country = country;
            ChangeDate = changedate;
            IgnoreWar = ignoreWar;
        }
    }

    public static class AreaChangeManager
    {

        // Adds an area to the dictionary with a country if it's not already in the dictionary
        public static void AssignAreaToCountry(Area area, Country country)
        {
            if (!GameData.Instance.AreaCountryMap.ContainsKey(area))
            {
                // If the area is not already in the dictionary, add it.
                GameData.Instance.AreaCountryMap.Add(area, country);
            }
            else
            {
                // If the area is already in the dictionary, simply update the country.
                GameData.Instance.AreaCountryMap[area] = country;
            }
        }

        /// <summary>
        /// Every area that belonged to <paramref name="nation"/> on <paramref name="date"/>, worked out
        /// by replaying the full ownership timeline (GameData.AreaChangeTimeline) up to that date.
        ///
        /// This exists because GameData.AreaCountryMap - and so Airport.Country / Area.GetCountry() -
        /// is *live* state that only ever describes the current game clock. Before a game starts it
        /// is the load-time placeholder (every area on Countries.First(), see GameData.SetAreaCountryMap),
        /// so anything that has to reason about a date the clock isn't at yet - the New Game wizard
        /// clamping hubs to the chosen airline's home country for the chosen start year - can't use it
        /// and would match nothing (known_bugs #40). The replay applies the same rule
        /// GameTasks.CheckAreaChanges applies to the live map: every change dated on/before
        /// <paramref name="date"/>, in (date-sorted) order, the last one winning per area. An area
        /// with no change on/before the date simply isn't owned by anyone yet, rather than being
        /// parked on a placeholder country.
        ///
        /// "Belonged to the nation" is a same-nation test, not strict Country identity - see
        /// <see cref="IsSameNation"/>.
        /// </summary>
        public static HashSet<Area> GetAreasOfNationOn(Country nation, DateTime date)
        {
            HashSet<Area> areas = new HashSet<Area>();
            if (nation == null)
                return areas;

            Dictionary<Area, Country> owners = new Dictionary<Area, Country>();
            foreach (AreaChange change in GameData.Instance.AreaChangeTimeline)
            {
                if (change.ChangeDate <= date)
                    owners[change.Area] = change.Country;
            }

            foreach (KeyValuePair<Area, Country> owned in owners)
            {
                if (IsSameNation(owned.Value, nation))
                    areas.Add(owned.Key);
            }

            return areas;
        }

        /// <summary>
        /// Whether two Country entries are the same nation at different points in its history.
        ///
        /// CountryData.json models a nation that changed shape as several Country entries - Germany
        /// (163), West Germany (1002), East Germany (1001) and German Reich (1013) are four, and
        /// AreaChangeData.json moves the same areas between them as the years pass (West/East
        /// Germany own areas 108/109 from 1949 to 1990) - and gives them all the same ISO2Code, so the
        /// ISO2 code is the lineage key (the same one AirlineData.json's CountryCode already uses to
        /// bind an airline to its Country). An airline's Country is resolved once, by
        /// FirstOrDefault on that ISO2 code, so it is always the *main* entry (Lufthansa = Germany 163):
        /// comparing by identity would find no airports at all for it during 1950-1990, when the areas
        /// belong to the West/East Germany entries instead.
        ///
        /// Known imprecision: East Germany shares the ISO2 code "DE" (its ISO3 is "DDR"), so a West
        /// German airline's home nation also includes the East German areas for 1949-1990. Fixing that
        /// properly means airlines referencing a home *area* rather than a country code - the TODO
        /// already in GameData.LoadAirlines - which is a schema change.
        /// </summary>
        public static bool IsSameNation(Country a, Country b)
        {
            if (ReferenceEquals(a, b))
                return true;

            return a != null && b != null
                && string.Equals(a.ISO2Code, b.ISO2Code, StringComparison.OrdinalIgnoreCase);
        }

        
    }
}
