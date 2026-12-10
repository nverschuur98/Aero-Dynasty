using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.RouteModels
{
    /// <summary>
    /// One scheduled round trip: an outbound leg, a turnaround, the inbound leg back, and one more
    /// turnaround before the airliner is free again, for one airliner on one day of the week.
    /// (Everywhere the UI says "round trip" it means exactly one of these; the route's
    /// ScheduledFlights.Count is its number of round trips per week.)
    /// </summary>
    public class RouteSchedule
    {
        // Private vars
        private const int _minutesPerDay = 24 * 60;
        private const int _minutesPerWeek = 7 * _minutesPerDay;

        // Public vars

        /// <summary>
        /// Time the airliner is on the ground between legs, and again after the inbound leg before it
        /// can start anything else. Fixed for every flight for now; the single place this number
        /// lives (Route's overlap check and the planner's free-slot search both go through it).
        /// </summary>
        public static readonly TimeSpan DefaultTurnaround = TimeSpan.FromMinutes(30);

        public RouteLeg Outbound { get; }
        public RouteLeg Inbound { get; }
        public Airliner AssignedAirliner { get; }
        public TimeSpan TurnaroundTime { get; set; }
        public bool NextDayArrival { get => (Outbound.IsNextDay || Inbound.IsNextDay) ? true : false; }

        /// <summary>
        /// How long the airliner is tied up by this round trip: outbound flight, turnaround, inbound
        /// flight, then the turnaround after landing. This is the window other flights of the same
        /// airliner must stay clear of.
        /// </summary>
        public TimeSpan OccupiedDuration => Outbound.FlightDuration + TurnaroundTime + Inbound.FlightDuration + TurnaroundTime;

        /// <summary>
        /// Minutes since Monday 00:00 at which the outbound leg departs (0 to 10,079). The week is the
        /// scheduling unit: a round trip that runs off the end of Sunday wraps back to Monday.
        /// </summary>
        public int WeekStartMinutes => DayIndex(Outbound.DepartureDay) * _minutesPerDay + (int)Outbound.DepartureTime.TotalMinutes;

        /// <summary>
        /// This specific flight's own rolling passenger/filling-percentage/demand-capture history -
        /// tracked per flight (not just per route) since a route's own numbers are an aggregation
        /// across all its flights (see Route.RouteStatistics), and a specific day/time slot's own
        /// performance would otherwise be lost in that blend.
        /// </summary>
        public RouteStatistics Statistics { get; }

        public RouteSchedule(Airport origin, Airport destination, DayOfWeek departureDay, TimeSpan departureTime, Airliner assignedAirliner)
        {
            TurnaroundTime = DefaultTurnaround;
            AssignedAirliner = assignedAirliner;
            Statistics = new RouteStatistics();

            RouteLeg _out = new RouteLeg(departureTime, departureDay, AssignedAirliner, origin, destination);

            // The inbound leg leaves one turnaround after the outbound lands. Worked out from the total
            // (departure + flight + turnaround) so a round trip that crosses midnight lands the inbound
            // departure on the right day and wall-clock time, instead of leaving it as "25:10" on the
            // outbound's day (known bug #43).
            TimeSpan inboundTotal = _out.DepartureTime + _out.FlightDuration + TurnaroundTime;
            int dayOffset = (int)Math.Floor(inboundTotal.TotalDays);
            TimeSpan _inDepartureTime = inboundTotal - TimeSpan.FromDays(dayOffset);
            DayOfWeek _inDepartureDay = (DayOfWeek)(((int)departureDay + dayOffset) % 7);

            RouteLeg _in = new RouteLeg(_inDepartureTime, _inDepartureDay, AssignedAirliner, destination, origin);

            Outbound = _out;
            Inbound = _in;
        }

        // Public funcs

        /// <summary>Monday = 0 ... Sunday = 6 (the planner and timetable show weeks starting on Monday).</summary>
        public static int DayIndex(DayOfWeek day) => ((int)day + 6) % 7;

        /// <summary>
        /// How long one leg takes for this airliner on this city pair - the same figure RouteLeg uses
        /// (distance / cruise speed, rounded up to whole minutes), reachable without building a whole
        /// RouteSchedule (which also allocates a statistics history).
        /// </summary>
        public static TimeSpan GetFlightDuration(Airport origin, Airport destination, Airliner airliner)
        {
            return new RouteLeg(TimeSpan.Zero, DayOfWeek.Monday, airliner, origin, destination).FlightDuration;
        }

        /// <summary>
        /// Full time an airliner is tied up by one round trip on this city pair, as
        /// <see cref="OccupiedDuration"/> would report it for a real schedule.
        /// </summary>
        public static TimeSpan GetRotationDuration(Airport origin, Airport destination, Airliner airliner)
        {
            TimeSpan flight = GetFlightDuration(origin, destination, airliner);
            return flight + DefaultTurnaround + flight + DefaultTurnaround;
        }

        /// <summary>
        /// Whether two half-open intervals on the circular week overlap. Starts are minutes since Monday
        /// 00:00; either interval may run past the end of the week, which is why the second one is also
        /// tested shifted a week either way (a Sunday-night round trip into Monday morning has to
        /// conflict with Monday's first flight).
        /// </summary>
        public static bool IntervalsOverlap(int startA, int lengthA, int startB, int lengthB)
        {
            int endA = startA + lengthA;
            int endB = startB + lengthB;

            for (int shift = -_minutesPerWeek; shift <= _minutesPerWeek; shift += _minutesPerWeek)
            {
                if (startB + shift < endA && endB + shift > startA)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether this round trip and another one (for the same airliner - the caller checks that)
        /// would need the airliner at the same time, turnarounds included.
        /// </summary>
        public bool ConflictsWith(RouteSchedule other)
        {
            return IntervalsOverlap(WeekStartMinutes, (int)OccupiedDuration.TotalMinutes,
                                    other.WeekStartMinutes, (int)other.OccupiedDuration.TotalMinutes);
        }
    }
}
