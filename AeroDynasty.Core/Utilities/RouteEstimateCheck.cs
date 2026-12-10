using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// TEMPORARY - remove once the route estimate is confirmed (this file, its csproj line and the call
    /// in GameTasks.CalculateRouteExecutions). Every week it estimates each of the player's routes at
    /// today's fares, and a week later writes to the game log what the simulation actually booked.
    /// Looking at the player is this check's doing; the estimate itself never does.
    /// </summary>
    internal static class RouteEstimateCheck
    {
        private static readonly IRouteEstimationService _estimates = new RouteEstimationService();

        private static DateTime _start;
        private static List<Sample> _samples = new List<Sample>();

        /// <summary>Called before a day's flights run, so everything booked is from earlier days.</summary>
        internal static void OnDayStart(DateTime currentDate)
        {
            try
            {
                int days = (currentDate.Date - _start).Days;

                // Mid-week: wait. Anything else is a finished week, or another game was loaded.
                if (_samples.Count > 0 && days >= 0 && days < 7)
                    return;

                if (days == 7)
                {
                    foreach (Sample sample in _samples.Where(s => GameData.Instance.Routes.Contains(s.Route)))
                        Report(sample, currentDate.AddDays(-1));
                }

                _start = currentDate.Date;
                _samples = GameData.Instance.Routes
                    .Where(r => r.Owner == GameData.Instance.UserData.Airline && r.ScheduledFlights.Count > 0)
                    .Select(r => new Sample
                    {
                        Route = r,
                        Estimate = _estimates.EstimateFares(r, FlightInputs.GetFares(r)),
                        Before = Totals.Of(r, currentDate),
                        Setup = DescribeSetup(r)
                    })
                    .ToList();
            }
            catch (Exception ex)
            {
                // The game loop does not survive an exception, and this is only a check.
                GameLogger.Log($"EstimateCheck failed: {ex}");
                _samples = new List<Sample>();
            }
        }

        private static void Report(Sample sample, DateTime lastDay)
        {
            string week = FormattableString.Invariant($"EstimateCheck {_start:yyyy-MM-dd} to {lastDay:yyyy-MM-dd}, {sample.Route.Name}");

            if (DescribeSetup(sample.Route) != sample.Setup)
            {
                GameLogger.Log($"{week}: skipped, schedules or fares on this pair changed during the week.");
                return;
            }

            Totals booked = Totals.Of(sample.Route, _start) - sample.Before;
            RouteEstimate estimate = sample.Estimate;

            bool matches = estimate.TotalPassengers == booked.Passengers && estimate.TotalSeats == booked.Seats
                && Math.Abs(estimate.TicketIncome.Amount - booked.Income) < 1
                && Math.Abs(estimate.OtherCosts.Amount - booked.OtherCosts) < 1;

            string verdict = matches ? "MATCH" : "DIFFERS";

            if (_start.Month != lastDay.AddDays(1).Month)
                verdict += " (month changed during the week)";

            GameLogger.Log(week + FormattableString.Invariant(
                $": {verdict}. Estimate/booked - passengers {estimate.TotalPassengers}/{booked.Passengers}, seats {estimate.TotalSeats}/{booked.Seats}, income {estimate.TicketIncome.Amount:0}/{booked.Income:0}, fuel {estimate.FuelCost.Amount:0}/{booked.Fuel:0}, other costs {estimate.OtherCosts.Amount:0}/{booked.OtherCosts:0}. Estimated load {estimate.LoadFactorPercentage:0}%, break-even {estimate.BreakEvenLoadFactorPercentage:0}%."));
        }

        // Every airline's flights and fares on the pair: if any of it changed, the week can't be compared.
        private static string DescribeSetup(Route route)
        {
            return string.Join(";", GameData.Instance.Routes
                .Where(r => (r.Origin == route.Origin && r.Destination == route.Destination)
                         || (r.Origin == route.Destination && r.Destination == route.Origin))
                .Select(r => string.Join(",", FlightInputs.GetFares(r).Select(f => $"{f.Price.Amount}/{f.IsOffered}"))
                    + "|" + string.Join(",", r.ScheduledFlights.Select(s => $"{s.WeekStartMinutes}/{s.AssignedAirliner.Model.Name}"))));
        }

        private class Sample
        {
            public Route Route;
            public RouteEstimate Estimate;
            public Totals Before;
            public string Setup;
        }

        // What a route's statistics hold from the month of a date onwards.
        private class Totals
        {
            public int Passengers;
            public int Seats;
            public double Income;
            public double Fuel;
            public double OtherCosts;

            public static Totals Of(Route route, DateTime from)
            {
                DateTime month = new DateTime(from.Year, from.Month, 1);
                List<RouteStatisticsPeriod> periods = route.RouteStatistics.Months.Where(m => m.Date >= month).ToList();

                return new Totals
                {
                    Passengers = periods.Sum(p => p.Passengers),
                    Seats = periods.Sum(p => p.AvailableSeats),
                    Income = periods.Sum(p => p.TicketIncome.Amount),
                    Fuel = periods.Sum(p => p.FuelCosts.Amount),
                    OtherCosts = periods.Sum(p => p.AirlinerCosts.Amount)
                };
            }

            public static Totals operator -(Totals a, Totals b)
            {
                return new Totals
                {
                    Passengers = a.Passengers - b.Passengers,
                    Seats = a.Seats - b.Seats,
                    Income = a.Income - b.Income,
                    Fuel = a.Fuel - b.Fuel,
                    OtherCosts = a.OtherCosts - b.OtherCosts
                };
            }
        }
    }
}
