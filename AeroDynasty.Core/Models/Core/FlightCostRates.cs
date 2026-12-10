using AeroDynasty.Core.Enums;
using System.Collections.Generic;

namespace AeroDynasty.Core.Models.Core
{
    /// <summary>
    /// The base amounts and factors of the flight costs, as written in Assets/CostData.json. Every
    /// Price is in <see cref="GlobalModifiers.PriceBaseYear"/> money. They are game-balance values, not
    /// historical research (see context/flight_costs_plan.md).
    /// </summary>
    public class FlightCostRates
    {
        /// <summary>Taxiing and waiting added to each leg's flight time, in hours.</summary>
        public double GroundHours { get; set; }

        /// <summary>Per flight crew member per block hour.</summary>
        public Price FlightCrewHourly { get; set; }

        /// <summary>Per cabin crew member per block hour.</summary>
        public Price CabinCrewHourly { get; set; }

        /// <summary>Per tonne of takeoff weight per block hour.</summary>
        public Price MaintenancePerTonneHour { get; set; }

        public IReadOnlyDictionary<EngineType, double> MaintenanceEngineFactor { get; set; }

        /// <summary>Years after production in which age adds nothing to maintenance.</summary>
        public int MaintenanceAgeFreeYears { get; set; }

        /// <summary>What every later year adds to the age factor (0.025 = 2.5%).</summary>
        public double MaintenanceAgePerYear { get; set; }

        public double MaintenanceAgeCap { get; set; }

        /// <summary>Maintenance factor once the type is no longer built.</summary>
        public double OutOfProductionFactor { get; set; }

        /// <summary>Per tonne of takeoff weight per departure.</summary>
        public Price AirportPerTonne { get; set; }

        /// <summary>Per 100 km for a 50 tonne aircraft.</summary>
        public Price NavigationUnitRate { get; set; }

        public Price HandlingPerPassenger { get; set; }
        public Price CateringPerPassenger { get; set; }

        /// <summary>What a service level's catering multiplies <see cref="CateringPerPassenger"/> by.</summary>
        public IReadOnlyDictionary<CateringLevel, double> CateringLevelFactor { get; set; }

        /// <summary>Storing an idle aircraft, per tonne of takeoff weight per month.</summary>
        public Price PreservationPerTonneMonth { get; set; }
    }
}
