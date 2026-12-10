using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using System;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The demand of one city pair, both directions, as looked up from RouteDemands
    /// (RouteMarketAnalysis.GetPairDemand / GetPairDemandsFrom). Looking up reads the whole table, so a
    /// caller comparing many destinations does it once and hands these to the route estimate.
    /// It holds the table's own entries: look up again after a month has passed.
    /// </summary>
    public class PairDemand
    {
        private readonly RouteDemand _fromFirst;
        private readonly RouteDemand _fromSecond;

        public Airport First { get; }
        public Airport Second { get; }

        /// <param name="fromFirst">Demand from <paramref name="first"/> to <paramref name="second"/>, or null if there is none.</param>
        /// <param name="fromSecond">Demand the other way, or null.</param>
        public PairDemand(Airport first, Airport second, RouteDemand fromFirst, RouteDemand fromSecond)
        {
            First = first;
            Second = second;
            _fromFirst = fromFirst;
            _fromSecond = fromSecond;
        }

        /// <summary>Whether this is the demand between these two airports, in either order.</summary>
        public bool IsFor(Airport a, Airport b) => (a == First && b == Second) || (a == Second && b == First);

        /// <summary>Passengers wanting to fly out of <paramref name="from"/> to the other end on one day.</summary>
        public int GetPassengers(Airport from, DayOfWeek day)
        {
            RouteDemand demand = from == First ? _fromFirst : _fromSecond;

            return demand != null ? demand[day] : 0;
        }
    }
}
