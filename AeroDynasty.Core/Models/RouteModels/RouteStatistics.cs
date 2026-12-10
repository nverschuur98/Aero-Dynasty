using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.RouteModels
{
    /// <summary>
    /// One cabin class's boarding outcome for one leg on one simulated day - built by
    /// GameTasks.CalculateRouteExecutions' per-class cascade and passed into
    /// RouteStatistics.UpdateCurrentMonth, one per class that had any seats/eligibility that leg.
    /// </summary>
    public class ClassBoardingResult
    {
        public Price TicketIncome { get; set; }
        public int Passengers { get; set; }
        public int AvailableSeats { get; set; }
        public double DemandMultiplier { get; set; }
    }

    public class RouteStatistics
    {
        // Private vars
        private readonly object _monthLock = new object(); // lock for adjusting months

        // Public vars
        public ObservableCollection<RouteStatisticsPeriod> Years { get; set; }
        public ObservableCollection<RouteStatisticsPeriod> Months { get; set; }
        public RouteStatisticsPeriod CurrentMonth
        {
            get => GetCurrentMonth();
        }
        public RouteStatisticsPeriod PreviousMonth
        {
            get => GetPreviousMonth();
        }

        // The three periods every financial/passenger/statistics view should use consistently:
        // current month (above), trailing 12 months, and year-to-date. Each is a fresh summed
        // RouteStatisticsPeriod (not itself tracked in Months/Years), so it's bindable exactly like
        // CurrentMonth/PreviousMonth are.
        /// <summary>
        /// The 12 most recent *completed* months - excludes the current, still-in-progress month
        /// (which only has a partial month's worth of activity, not a comparable full month) rather
        /// than including it and dropping the 12th-oldest month to compensate.
        /// </summary>
        public RouteStatisticsPeriod Last12Months
        {
            get
            {
                DateTime currentMonthDate = GetCurrentMonth()?.Date ?? GameState.Instance.CurrentDate;
                return Sum(Months.Where(m => m.Date < currentMonthDate).OrderByDescending(m => m.Date).Take(12));
            }
        }
        /// <summary>
        /// The previous calendar month plus the current month so far. The live headline figures (load
        /// factor, market share, a round trip's load) use this instead of CurrentMonth, because a
        /// calendar month starts empty: on the 1st CurrentMonth has no seats and no passengers, so any
        /// ratio built from it would drop to nothing and then start climbing again. This window is never
        /// empty once the route has flown, and it rolls on smoothly - a ratio over it only shifts when the
        /// oldest month drops out, not to zero. Safe when a month is missing (it just sums what exists).
        /// </summary>
        public RouteStatisticsPeriod RecentMonths
        {
            get
            {
                DateTime now = GameState.Instance.CurrentDate;
                DateTime previousMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-1);

                return Sum(Months.Where(m => m.Date >= previousMonth));
            }
        }

        /// <summary>
        /// Income minus costs over roughly the last 30 days, worked out from the monthly buckets: this
        /// month so far (capped to 30 days' worth) plus the tail of last month, assuming last month's money
        /// came in evenly. An estimate - the game only keeps monthly totals - but, unlike CurrentMonth, it
        /// never restarts from zero on the 1st. One implementation shared by the route page and the routes
        /// overview so the two always agree.
        /// </summary>
        public double EstimateBalanceLast30Days()
        {
            DateTime now = GameState.Instance.CurrentDate;
            int elapsed = Math.Max(1, now.Day);
            DateTime previousMonthStart = new DateTime(now.Year, now.Month, 1).AddMonths(-1);

            double current = GetCurrentMonth()?.Balance.Amount ?? 0;
            double previous = GetPreviousMonth()?.Balance.Amount ?? 0;

            double thisMonthPart = current * Math.Min(30, elapsed) / elapsed;
            double lastMonthPart = elapsed >= 30
                ? 0
                : previous * (30 - elapsed) / DateTime.DaysInMonth(previousMonthStart.Year, previousMonthStart.Month);

            return thisMonthPart + lastMonthPart;
        }

        /// <summary>
        /// The balance of each of the most recent COMPLETED months, oldest first (at most
        /// <paramref name="count"/>) - what a small trend chart should plot. Unlike
        /// <see cref="MonthlyBalanceTrend"/> it leaves out the current, half-finished month, which would
        /// otherwise show up as a misleading dip at the end of the line.
        /// </summary>
        public IReadOnlyList<double> GetCompletedMonthlyBalances(int count)
        {
            DateTime now = GameState.Instance.CurrentDate;
            DateTime currentMonthStart = new DateTime(now.Year, now.Month, 1);

            return Months
                .Where(m => m.Date < currentMonthStart)
                .OrderByDescending(m => m.Date)
                .Take(count)
                .OrderBy(m => m.Date)
                .Select(m => m.Balance.Amount)
                .ToList();
        }

        public RouteStatisticsPeriod Ytd
        {
            get => Sum(Months.Where(m => m.Date.Year == GameState.Instance.CurrentDate.Year));
        }

        /// <summary>
        /// True filling rate over the trailing 12 months - total passengers carried over total seats
        /// offered, not an average of each month's own percentage (which would let a low-volume month
        /// skew the result as much as a high-volume one). Zero-guarded like
        /// RouteStatisticsPeriod.Margin, unlike RouteStatisticsPeriod.FillingPercentage itself (which
        /// deliberately returns NaN for a seatless period - LifetimeFillingPercentage's own average
        /// relies on that NaN to filter such months out, so it can't be zero-guarded there without
        /// breaking that; here there's no such average to protect, so the zero-guard is safe and
        /// avoids ever displaying "NaN %" for a route with no flights scheduled yet).
        /// </summary>
        public double Average12MonthFillingPercentage
        {
            get
            {
                RouteStatisticsPeriod last12Months = Last12Months;
                return last12Months.AvailableSeats > 0 ? (double)last12Months.Passengers / last12Months.AvailableSeats * 100 : 0;
            }
        }

        public double LifetimePassengers
        {
            get
            {
                double lastYears = Years.Sum(y => y.Passengers);
                double lastMonths = Months.Where(m => m.Date.Year == GameState.Instance.CurrentDate.Year).Sum(m => m.Passengers);
                return lastYears + lastMonths;
            }
        }
        public Price LifetimeBalance
        {
            get
            {
                double lastYears = Years.Sum(y => y.Balance.Amount);
                double lastMonths = Months.Where(m => m.Date.Year == GameState.Instance.CurrentDate.Year).Sum(m => m.Balance.Amount);
                return new Price (lastYears + lastMonths);
            }
        }
        public double LifetimeFillingPercentage
        {
            get
            {
                try
                {
                    var validMonths = Months
                        .Where(m => m.Date.Year == GameState.Instance.CurrentDate.Year && !double.IsNaN(m.FillingPercentage))
                        .ToList();

                    if (validMonths.Count == 0)
                        return 0.0; // Return 0 if no valid months exist to avoid division by zero

                    return validMonths.Sum(m => m.FillingPercentage) / validMonths.Count;
                }
                catch (Exception ex)
                {
                    throw; // Avoid rethrowing 'ex' directly (preserves stack trace)
                }
            }
        }

        // Trend helpers - oldest-to-newest (Date, Value) projections of Months, for charting (e.g.
        // TrendSparkline, which uses the Date half for its month-by-month axis labels).
        public IEnumerable<(DateTime Date, double Value)> MonthlyBalanceTrend
        {
            get => Months.OrderBy(m => m.Date).Select(m => (m.Date, m.Balance.Amount));
        }
        public IEnumerable<(DateTime Date, double Value)> MonthlyDemandCaptureTrend
        {
            get => Months.OrderBy(m => m.Date).Select(m => (m.Date, m.AverageDemandCapture));
        }


        public RouteStatistics()
        {
            Years = new ObservableCollection<RouteStatisticsPeriod>();
            Months = new ObservableCollection<RouteStatisticsPeriod>();

            // Initiate the Months
            DateTime Date = GameState.Instance.CurrentDate.AddYears(-1);
            Date = Date.AddDays(-1 * (Date.Day - 1));

            for (int i = 0; i <= 12; i++)
            {
                RouteStatisticsPeriod period = new RouteStatisticsPeriod(Date.AddMonths(i));
                Months.Add(period);
            }
        }

        public RouteStatisticsPeriod GetCurrentMonth()
        {
            return Months.FirstOrDefault(m => m.Date.Year == GameState.Instance.CurrentDate.Year && m.Date.Month == GameState.Instance.CurrentDate.Month);
        }

        public RouteStatisticsPeriod GetPreviousMonth()
        {
            return Months.FirstOrDefault(m => m.Date.Year == GameState.Instance.CurrentDate.AddMonths(-1).Year && m.Date.Month == GameState.Instance.CurrentDate.AddMonths(-1).Month);
        }

        public void ChangeCurrentMonth(DateTime currentDate)
        {
            lock (_monthLock) // Ensure only one thread enters this block at a time
            {
                // Check if the month already exists to avoid duplicates
                if (Months.Any(m => m.Date.Year == currentDate.Year && m.Date.Month == currentDate.Month))
                {
                    return; // The month already exists, so exit
                }

                // Check if it's a new year
                if (currentDate.Month == 1)
                {
                    // Sum up last year
                    RouteStatisticsPeriod year = new RouteStatisticsPeriod(new DateTime(currentDate.AddYears(-1).Year, 1, 1));

                    // Get data
                    List<RouteStatisticsPeriod> yearData = Months.Where(m => m.Date.Year == year.Date.Year).ToList();

                    // Sum financial data - AirlinerCosts/FuelCosts aren't tracked per class (a flight's
                    // fuel burn doesn't depend on its cabin mix), everything else is (see ByClass).
                    year.AirlinerCosts.Amount = yearData.Sum(m => m.AirlinerCosts.Amount);
                    year.FuelCosts.Amount = yearData.Sum(m => m.FuelCosts.Amount);

                    foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                    {
                        ClassPeriodStats yearClass = year.ByClass[cabinClass];
                        yearClass.TicketIncome.Amount = yearData.Sum(m => m.ByClass[cabinClass].TicketIncome.Amount);
                        yearClass.Passengers = yearData.Sum(m => m.ByClass[cabinClass].Passengers);
                        yearClass.AvailableSeats = yearData.Sum(m => m.ByClass[cabinClass].AvailableSeats);
                        yearClass.DemandMultiplierSum = yearData.Sum(m => m.ByClass[cabinClass].DemandMultiplierSum);
                        yearClass.DemandMultiplierSampleCount = yearData.Sum(m => m.ByClass[cabinClass].DemandMultiplierSampleCount);
                    }

                    Years.Add(year);
                }

                // Create the new month
                RouteStatisticsPeriod newMonth = new RouteStatisticsPeriod(currentDate);
                Months.Add(newMonth);

                // Check if total amount of months is exceeded, remove unnecessary data
                if (Months.Count > 13) // Keep 13 months, so one year plus the same current month last year
                {
                    Months.RemoveAt(0); // Remove the oldest entry
                }
            }
        }

        /// <summary>
        /// Records one leg's boarding outcome for one day, per cabin class - <paramref name="classResults"/>
        /// only needs an entry for classes that actually had any activity that leg (see
        /// GameTasks.CalculateRouteExecutions); AirlinerCosts/FuelCosts are per-leg, not per-class.
        /// </summary>
        public void UpdateCurrentMonth(DateTime currentDate, IReadOnlyDictionary<CabinClass, ClassBoardingResult> classResults, Price airlinerCosts, Price fuelCosts)
        {
            // The whole check-then-mutate sequence needs to be atomic, not just ChangeCurrentMonth's
            // own body - a single RouteSchedule's Outbound and Inbound legs can land in different
            // (Origin, Destination) groups in GameTasks.CalculateRouteExecutions, which run on
            // different parallel Task.Run batches. Without this lock, two threads could both call
            // UpdateCurrentMonth on the same Statistics instance (this schedule's) at the same time -
            // e.g. both reading Months.FirstOrDefault while the other is concurrently mutating it via
            // ChangeCurrentMonth's Months.Add, which throws "Collection was modified" from List's
            // enumerator, or two threads racing on the same RouteStatisticsPeriod's += fields below.
            lock (_monthLock)
            {
                // Check if the month exists in the list
                if (Months.FirstOrDefault(m => m.Date.Year == currentDate.Year && m.Date.Month == currentDate.Month) == null)
                {
                    ChangeCurrentMonth(currentDate);
                }

                RouteStatisticsPeriod month = Months.FirstOrDefault(m => m.Date.Year == currentDate.Year && m.Date.Month == currentDate.Month);

                // Update financial properties - not per class, see the summary above.
                month.AirlinerCosts += airlinerCosts;
                month.FuelCosts += fuelCosts;

                // Update per-class passenger/revenue/demand-capture properties
                foreach (KeyValuePair<CabinClass, ClassBoardingResult> entry in classResults)
                {
                    ClassPeriodStats classStats = month.ByClass[entry.Key];
                    classStats.TicketIncome += entry.Value.TicketIncome;
                    classStats.Passengers += entry.Value.Passengers;
                    classStats.AvailableSeats += entry.Value.AvailableSeats;
                    classStats.DemandMultiplierSum += entry.Value.DemandMultiplier;
                    classStats.DemandMultiplierSampleCount += 1;
                }
            }
        }

        /// <summary>
        /// Builds a new RouteStatistics whose Months/Years are the date-matched sum of every
        /// source's own Months/Years - used by Route.RouteStatistics to roll up from its
        /// ScheduledFlights, each of which is the real, independently-updated source of truth (see
        /// RouteSchedule.Statistics). The route itself is never updated directly any more.
        /// </summary>
        public static RouteStatistics Aggregate(IEnumerable<RouteStatistics> sources)
        {
            RouteStatistics result = new RouteStatistics();

            foreach (RouteStatistics source in sources)
            {
                // Must take the same lock UpdateCurrentMonth/ChangeCurrentMonth use to mutate this
                // source's Months/Years (see that lock's own comment) - GameTasks.CalculateRouteExecutions
                // writes to them from parallel background threads, and Route.RouteStatistics (which
                // calls Aggregate) is now read repeatedly while the game is running, not just once when
                // a page opens (see RouteViewModel.Refresh/RoutesViewModel.Refresh). Without this lock,
                // enumerating Months here while a write is in flight on another thread throws
                // "Collection was modified; enumeration operation may not execute."
                lock (source._monthLock)
                {
                    AddInto(result.Months, source.Months);
                    AddInto(result.Years, source.Years);
                }
            }

            return result;
        }

        private static void AddInto(ObservableCollection<RouteStatisticsPeriod> target, ObservableCollection<RouteStatisticsPeriod> source)
        {
            foreach (RouteStatisticsPeriod sourcePeriod in source)
            {
                RouteStatisticsPeriod targetPeriod = target.FirstOrDefault(p => p.Date == sourcePeriod.Date);

                if (targetPeriod == null)
                {
                    // Only expected for Years, which starts empty (only Months is auto-populated by
                    // the constructor) - Months should always find a match, since every RouteStatistics
                    // instance builds the same rolling window off the same GameState.CurrentDate.
                    targetPeriod = new RouteStatisticsPeriod(sourcePeriod.Date);
                    target.Add(targetPeriod);
                }

                Add(targetPeriod, sourcePeriod);
            }
        }

        /// <summary>
        /// Sums a set of periods into a single fresh RouteStatisticsPeriod - shared by
        /// Last12Months/Ytd (summing one RouteStatistics' own Months) and AddInto (summing matching
        /// periods across multiple RouteStatistics instances).
        /// </summary>
        private static RouteStatisticsPeriod Sum(IEnumerable<RouteStatisticsPeriod> periods)
        {
            RouteStatisticsPeriod result = new RouteStatisticsPeriod(GameState.Instance.CurrentDate);

            foreach (RouteStatisticsPeriod period in periods)
                Add(result, period);

            return result;
        }

        private static void Add(RouteStatisticsPeriod target, RouteStatisticsPeriod source)
        {
            target.AirlinerCosts += source.AirlinerCosts;
            target.FuelCosts += source.FuelCosts;

            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                ClassPeriodStats targetClass = target.ByClass[cabinClass];
                ClassPeriodStats sourceClass = source.ByClass[cabinClass];

                targetClass.TicketIncome += sourceClass.TicketIncome;
                targetClass.Passengers += sourceClass.Passengers;
                targetClass.AvailableSeats += sourceClass.AvailableSeats;
                targetClass.DemandMultiplierSum += sourceClass.DemandMultiplierSum;
                targetClass.DemandMultiplierSampleCount += sourceClass.DemandMultiplierSampleCount;
            }
        }
    }
}
