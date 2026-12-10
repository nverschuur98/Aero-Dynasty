using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// What one airline's flights on one city pair would do in a week: both directions, all seven days.
    /// A snapshot of today - rivals keep their schedules and fares, and fuel, prices and demand stay
    /// where they are.
    /// </summary>
    public class RouteEstimate
    {
        /// <summary>Passengers per week in each cabin; all four cabins are always present.</summary>
        public IReadOnlyDictionary<CabinClass, int> Passengers { get; }

        /// <summary>Seats for sale per week in each cabin; 0 for a cabin that is not sold.</summary>
        public IReadOnlyDictionary<CabinClass, int> Seats { get; }

        public Price TicketIncome { get; }

        /// <summary>Per category, negative amounts, like FlightCostService returns them.</summary>
        public FlightCostBreakdown Costs { get; }

        /// <summary>
        /// The load factor, in percent, at which ticket income would just cover the costs, assuming the
        /// estimated cabin mix. Above 100 means a full aircraft still loses money; infinity means each
        /// passenger costs more than they pay, or there are no seats to sell.
        /// </summary>
        public double BreakEvenLoadFactorPercentage { get; }

        /// <summary>
        /// The weekdays EstimateNewRoute assumed a round trip leaves on, one entry per round trip, so
        /// the caller can schedule exactly those. Empty for EstimateFares, which uses the route's own.
        /// </summary>
        public IReadOnlyList<DayOfWeek> DepartureDays { get; }

        public int TotalPassengers => Passengers.Values.Sum();
        public int TotalSeats => Seats.Values.Sum();
        public Price FuelCost => Costs[CostCategory.Fuel];
        public Price OtherCosts => Costs.Total - FuelCost;

        /// <summary>Income plus the (negative) costs. Fixed costs of owning the aircraft do not exist yet.</summary>
        public Price Result => TicketIncome + Costs.Total;

        public double LoadFactorPercentage => TotalSeats > 0 ? (double)TotalPassengers / TotalSeats * 100 : 0;

        internal RouteEstimate(IReadOnlyDictionary<CabinClass, int> passengers, IReadOnlyDictionary<CabinClass, int> seats,
            Price ticketIncome, FlightCostBreakdown costs, double breakEvenLoadFactorPercentage, IReadOnlyList<DayOfWeek> departureDays)
        {
            Passengers = passengers;
            Seats = seats;
            TicketIncome = ticketIncome;
            Costs = costs;
            BreakEvenLoadFactorPercentage = breakEvenLoadFactorPercentage;
            DepartureDays = departureDays;
        }
    }
}
