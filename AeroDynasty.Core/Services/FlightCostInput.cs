using AeroDynasty.Core.Models.AircraftModels;
using System;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// Everything about one leg that its cost depends on. A model and a production date rather than
    /// an Airliner, so an aircraft nobody owns yet can be priced too.
    /// </summary>
    public class FlightCostInput
    {
        public double Distance { get; }
        public TimeSpan FlightDuration { get; }
        public AircraftModel Model { get; }
        public DateTime ProductionDate { get; }

        /// <summary>Passengers on board, all cabins together.</summary>
        public int Passengers { get; }

        public FlightCostInput(double distance, TimeSpan flightDuration, AircraftModel model, DateTime productionDate, int passengers)
        {
            Distance = distance;
            FlightDuration = flightDuration;
            Model = model;
            ProductionDate = productionDate;
            Passengers = passengers;
        }
    }
}
