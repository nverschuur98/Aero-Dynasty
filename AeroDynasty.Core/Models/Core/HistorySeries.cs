using System;
using System.Collections.Generic;
using System.Linq;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.Core.Models.Core
{
    /// <summary>
    /// One value in a <see cref="HistorySeries"/> - the running total for one month (Date = the 1st of
    /// that month) or, once aged out of the rolling window, one whole year (Date = 1 Jan of that year).
    /// </summary>
    public class HistoryEntry
    {
        public DateTime Date { get; set; }
        public double Value { get; set; }
    }

    /// <summary>
    /// A single scalar metric tracked over game time - the generalised, reusable version of what
    /// RouteStatistics does per route (see AeroDynasty.AI/context/technology_plan.md, "Generalised
    /// history model"). Keeps month-level detail for a rolling ~13 months; older months are folded into
    /// per-year totals. Compose several instances for a multi-metric entity - this type is deliberately
    /// single-metric and currency-agnostic (it stores <see cref="double"/>), so it works equally for a
    /// cash line, a passenger count, or anything else.
    ///
    /// Not thread-safe. v1 only ever writes it from the single-threaded monthly research task; add a
    /// lock (cf. RouteStatistics._monthLock) before writing it from parallel simulation code.
    /// </summary>
    public class HistorySeries : _BaseModel
    {
        /// <summary>
        /// Month-level buckets, one per calendar month. Rolling: only the current month plus the 12
        /// preceding months are retained here; anything older has been folded into <see cref="Years"/>.
        /// </summary>
        public List<HistoryEntry> Months { get; } = new List<HistoryEntry>();

        /// <summary>
        /// Year-level buckets, one per fully-elapsed year - each is the sum of that year's months after
        /// they aged out of <see cref="Months"/>.
        /// </summary>
        public List<HistoryEntry> Years { get; } = new List<HistoryEntry>();

        private static DateTime MonthStart(DateTime date) => new DateTime(date.Year, date.Month, 1);
        private static DateTime YearStart(DateTime date) => new DateTime(date.Year, 1, 1);

        /// <summary>
        /// Adds <paramref name="delta"/> into the bucket for <paramref name="date"/>'s month (creating
        /// it if needed), then rolls any now-aged-out months into <see cref="Years"/>. Pass the current
        /// game date.
        /// </summary>
        public void Add(DateTime date, double delta)
        {
            DateTime monthStart = MonthStart(date);
            HistoryEntry entry = Months.FirstOrDefault(e => e.Date == monthStart);

            if (entry == null)
            {
                entry = new HistoryEntry { Date = monthStart, Value = 0.0 };
                Months.Add(entry);
            }

            entry.Value += delta;

            Roll(date);
            OnPropertyChanged(string.Empty);
        }

        /// <summary>
        /// Folds every month bucket older than the rolling window (current month + 12 preceding) into
        /// the matching <see cref="Years"/> bucket and drops it from <see cref="Months"/>. Purely a
        /// storage-bounding step - the computed properties below filter by date and are correct with or
        /// without it having run, and the fold is atomic per month so <see cref="LifetimeTotal"/> stays
        /// exact throughout. Pass the current game date.
        /// </summary>
        public void Roll(DateTime currentDate)
        {
            DateTime windowStart = MonthStart(currentDate).AddMonths(-12);
            List<HistoryEntry> aged = Months.Where(e => e.Date < windowStart).ToList();

            if (aged.Count == 0)
                return;

            foreach (HistoryEntry month in aged)
            {
                DateTime yearStart = YearStart(month.Date);
                HistoryEntry year = Years.FirstOrDefault(e => e.Date == yearStart);

                if (year == null)
                {
                    year = new HistoryEntry { Date = yearStart, Value = 0.0 };
                    Years.Add(year);
                }

                year.Value += month.Value;
                Months.Remove(month);
            }

            Months.Sort((a, b) => a.Date.CompareTo(b.Date));
            Years.Sort((a, b) => a.Date.CompareTo(b.Date));
        }

        /// <summary>Value recorded so far for the current game month (0 if none).</summary>
        public double CurrentMonth =>
            Months.FirstOrDefault(e => e.Date == MonthStart(GameState.Instance.CurrentDate))?.Value ?? 0.0;

        /// <summary>Sum over the current calendar year (months + any already-archived year bucket).</summary>
        public double Ytd
        {
            get
            {
                int year = GameState.Instance.CurrentDate.Year;
                return Months.Where(e => e.Date.Year == year).Sum(e => e.Value)
                     + Years.Where(e => e.Date.Year == year).Sum(e => e.Value);
            }
        }

        /// <summary>Sum over the 12 most recent completed months (the current, still-partial month excluded).</summary>
        public double Last12Months
        {
            get
            {
                DateTime currentMonthStart = MonthStart(GameState.Instance.CurrentDate);
                return Months
                    .Where(e => e.Date < currentMonthStart)
                    .OrderByDescending(e => e.Date)
                    .Take(12)
                    .Sum(e => e.Value);
            }
        }

        /// <summary>Everything ever recorded - archived years plus whatever is still in <see cref="Months"/>.</summary>
        public double LifetimeTotal => Years.Sum(e => e.Value) + Months.Sum(e => e.Value);

        /// <summary>Value recorded for <paramref name="date"/>'s month (0 if none) - for per-column table lookups.</summary>
        public double ValueForMonth(DateTime date) =>
            Months.FirstOrDefault(e => e.Date == MonthStart(date))?.Value ?? 0.0;

        /// <summary>
        /// Value recorded in one calendar year: months still in the rolling window plus whatever of that
        /// year has already been folded into <see cref="Years"/> (a month is in exactly one of the two).
        /// </summary>
        public double ValueForYear(int year) =>
            Months.Where(e => e.Date.Year == year).Sum(e => e.Value)
            + Years.Where(e => e.Date.Year == year).Sum(e => e.Value);

        /// <summary>
        /// A new series whose buckets are the date-matched sum of every input series' buckets - for
        /// rolling up many series of the same metric into one. Not consumed in v1; part of the
        /// primitive's contract for when RouteStatistics is re-expressed on this type.
        /// </summary>
        public static HistorySeries Aggregate(IEnumerable<HistorySeries> sources)
        {
            HistorySeries result = new HistorySeries();

            foreach (HistorySeries source in sources)
            {
                AddInto(result.Months, source.Months);
                AddInto(result.Years, source.Years);
            }

            result.Months.Sort((a, b) => a.Date.CompareTo(b.Date));
            result.Years.Sort((a, b) => a.Date.CompareTo(b.Date));
            return result;
        }

        private static void AddInto(List<HistoryEntry> target, List<HistoryEntry> source)
        {
            foreach (HistoryEntry entry in source)
            {
                HistoryEntry match = target.FirstOrDefault(e => e.Date == entry.Date);

                if (match == null)
                {
                    match = new HistoryEntry { Date = entry.Date, Value = 0.0 };
                    target.Add(match);
                }

                match.Value += entry.Value;
            }
        }
    }
}
