using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.RouteModels
{
    public class RouteLeg
    {
        // Private vars

        // Public vars
        public TimeSpan DepartureTime { get; set; }
        public DayOfWeek DepartureDay { get; set; }
        public TimeSpan FlightDuration { get { return _flightDuration; } }
        public TimeSpan ArrivalTime { get { return _arrivalTime; } }
        public DayOfWeek ArrivalDay { get { return _arrivalDay; } }
        public Airliner AssignedAirliner { get; set; }
        public Airport Origin { get; set; }
        public Airport Destination { get; set; }
        public String Name { get { return _name; } }
        public bool IsNextDay { get => isNextDay(); }

        /// <summary>
        /// Creates a routeleg which is one leg of a route, from Origin to Destination, using the assigned airliner. 
        /// </summary>
        /// <param name="departureTime"></param>
        /// <param name="departureDay"></param>
        /// <param name="assignedAirliner"></param>
        /// <param name="origin"></param>
        /// <param name="destination"></param>
        public RouteLeg(TimeSpan departureTime, DayOfWeek departureDay, Airliner assignedAirliner, Airport origin, Airport destination)
        {
            DepartureTime = departureTime;
            DepartureDay = departureDay;
            AssignedAirliner = assignedAirliner;
            Origin = origin;
            Destination = destination;
        }

        // Private funcs
        private TimeSpan _flightDuration
        {
            get => GetFlightDuration(Origin, Destination, AssignedAirliner.Model);
        }

        /// <summary>
        /// Whole days between the departure day and the day this leg lands: 0 for a same-day flight, 1
        /// for one that crosses midnight. (Departure time + flight time, floored to whole days - this is
        /// the figure the old `ArrivalTime &lt; DepartureTime` test was trying to detect, which could
        /// never be true because ArrivalTime used to be left unwrapped past 24:00. Known bug #43.)
        /// </summary>
        public int ArrivalDayOffset => (int)Math.Floor((DepartureTime + FlightDuration).TotalDays);

        /// <summary>
        /// Wall-clock arrival time, always within one day (a 23:30 departure with a 1h20 flight lands at
        /// 00:50 on ArrivalDay, not "24:50"). Use ArrivalDayOffset/ArrivalDay for which day that is.
        /// </summary>
        private TimeSpan _arrivalTime
        {
            get
            {
                TimeSpan total = DepartureTime + FlightDuration;
                return total - TimeSpan.FromDays(Math.Floor(total.TotalDays));
            }
        }

        private DayOfWeek _arrivalDay
        {
            get
            {
                return (DayOfWeek)(((int)DepartureDay + ArrivalDayOffset) % 7);
            }
        }

        private bool isNextDay()
        {
            return ArrivalDayOffset > 0;
        }

        private String _name
        {
            get
            {
                return Origin.ICAO + " - " + Destination.ICAO;
            }
        }

        // Public funcs

        /// <summary>
        /// Distance / cruise speed, rounded up to whole minutes. By model, so it also answers for an
        /// aircraft nobody owns yet.
        /// </summary>
        public static TimeSpan GetFlightDuration(Airport origin, Airport destination, AircraftModel model)
        {
            double distance = GeoUtilities.CalculateDistance(origin.Coordinates, destination.Coordinates);
            TimeSpan flightTime = TimeSpan.FromHours(distance / model.CruisingSpeed);
            return new TimeSpan(0, (int)Math.Ceiling(flightTime.TotalMinutes), 0);
        }
    }
}
