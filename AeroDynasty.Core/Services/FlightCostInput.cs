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

        /// <summary>Cabin crew flying this leg. Not read from the model: the service level adds or removes.</summary>
        public int CabinCrew { get; }

        /// <summary>Passengers on board, all cabins together.</summary>
        public int Passengers { get; }

        /// <summary>
        /// Passengers counted by what they are served: each cabin's passengers times its catering level's
        /// factor. Equal to <see cref="Passengers"/> with Basic catering everywhere.
        /// </summary>
        public double CateringPassengers { get; }

        public FlightCostInput(double distance, TimeSpan flightDuration, AircraftModel model, DateTime productionDate, int cabinCrew, int passengers, double cateringPassengers)
        {
            Distance = distance;
            FlightDuration = flightDuration;
            Model = model;
            ProductionDate = productionDate;
            CabinCrew = cabinCrew;
            Passengers = passengers;
            CateringPassengers = cateringPassengers;
        }
    }
}
