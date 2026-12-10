using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.WPF.Views.Shared;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>
    /// Turns game numbers into the rows, columns and cells a <see cref="StatementTable"/> shows, so the
    /// Finance page and the route page format money, counts and percentages the same way and the table
    /// control itself never touches Core. Every row it builds is laid out as
    /// [YTD, This month, month 1 (the newest completed one), month 2, ... back to 12 months ago] - the
    /// order <see cref="Monthly"/> gives the columns.
    /// </summary>
    public static class StatementBuilder
    {
        /// <summary>How many summary columns lead every row (YTD and This month).</summary>
        public const int SummaryColumnCount = 2;

        // ---- Columns ----

        /// <summary>
        /// The standard monthly column set: YTD and This month pinned, then the given months newest first
        /// (last month, 2 months back ... 12 months back). Titles are the per-column names used in
        /// tooltips ("Jul 1948"), index-aligned with the columns.
        /// </summary>
        public static (List<StatementColumn> Columns, List<string> Titles) Monthly(IReadOnlyList<DateTime> monthsNewestFirst)
        {
            DateTime now = GameState.Instance.CurrentDate;
            CultureInfo culture = CultureInfo.CurrentCulture;
            int daysInYear = DateTime.IsLeapYear(now.Year) ? 366 : 365;
            int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);

            List<StatementColumn> columns = new List<StatementColumn>
            {
                new StatementColumn
                {
                    Header = "YTD",
                    SubHeader = $"{(double)now.DayOfYear / daysInYear * 100:0}% of {now.Year}",
                    Kind = StatementColumnKind.Summary,
                    Progress = (double)now.DayOfYear / daysInYear * 100
                },
                new StatementColumn
                {
                    Header = "This month",
                    SubHeader = $"day {now.Day} of {daysInMonth}",
                    Kind = StatementColumnKind.Summary,
                    IsOpen = true,
                    Progress = (double)now.Day / daysInMonth * 100,
                    HasDivider = true
                }
            };

            List<string> titles = new List<string>
            {
                $"Year to date {now.Year}",
                $"{now.ToString("MMM yyyy", culture)} so far"
            };

            for (int i = 0; i < monthsNewestFirst.Count; i++)
            {
                DateTime month = monthsNewestFirst[i];

                // The year is written on the first column and wherever it changes from the (newer) column before it.
                bool showYear = i == 0 || monthsNewestFirst[i - 1].Year != month.Year;

                columns.Add(new StatementColumn
                {
                    Header = month.ToString("MMM", culture),
                    SubHeader = showYear ? month.Year.ToString(culture) : string.Empty,
                    Kind = StatementColumnKind.Period,
                    // A January column ends where the previous year begins, i.e. on its trailing (right) edge.
                    HasDivider = month.Month == 1 && i < monthsNewestFirst.Count - 1
                });

                titles.Add(month.ToString("MMM yyyy", culture));
            }

            return (columns, titles);
        }

        /// <summary>
        /// [YTD, current month, the given months] of a statistics object, matching months by date; a month
        /// the object has no record of counts as an empty period. Lets a sub-group (one aircraft type, one
        /// airliner) be laid out against the same columns as the whole.
        /// </summary>
        public static List<RouteStatisticsPeriod> PeriodsLike(RouteStatistics stats, IReadOnlyList<RouteStatisticsPeriod> monthsNewestFirst)
        {
            List<RouteStatisticsPeriod> periods = new List<RouteStatisticsPeriod>
            {
                stats.Ytd,
                stats.CurrentMonth ?? new RouteStatisticsPeriod(GameState.Instance.CurrentDate)
            };

            foreach (RouteStatisticsPeriod month in monthsNewestFirst)
                periods.Add(stats.Months.FirstOrDefault(m => m.Date == month.Date) ?? new RouteStatisticsPeriod(month.Date));

            return periods;
        }

        // ---- Yearly ----

        /// <summary>
        /// The yearly column set: All time pinned, then the current (open) year, then the completed years
        /// newest first. Titles are index-aligned with the columns, as in <see cref="Monthly"/>.
        /// </summary>
        public static (List<StatementColumn> Columns, List<string> Titles) Yearly(IReadOnlyList<int> pastYearsNewestFirst)
        {
            DateTime now = GameState.Instance.CurrentDate;
            int daysInYear = DateTime.IsLeapYear(now.Year) ? 366 : 365;
            double elapsed = (double)now.DayOfYear / daysInYear * 100;
            int firstYear = pastYearsNewestFirst.Count > 0 ? pastYearsNewestFirst[pastYearsNewestFirst.Count - 1] : now.Year;

            List<StatementColumn> columns = new List<StatementColumn>
            {
                new StatementColumn { Header = "All time", SubHeader = $"since {firstYear}", Kind = StatementColumnKind.Summary, HasDivider = true },
                new StatementColumn { Header = $"{now.Year} YTD", SubHeader = $"{elapsed:0}% of the year", Kind = StatementColumnKind.Period, IsOpen = true, Progress = elapsed }
            };

            List<string> titles = new List<string> { "All time", $"{now.Year} so far" };

            foreach (int year in pastYearsNewestFirst)
            {
                columns.Add(new StatementColumn { Header = year.ToString(CultureInfo.CurrentCulture), SubHeader = "full year", Kind = StatementColumnKind.Period });
                titles.Add(year.ToString(CultureInfo.CurrentCulture));
            }

            return (columns, titles);
        }

        /// <summary>
        /// [All time, year to date, the given completed years] of a statistics object - the yearly
        /// counterpart of <see cref="PeriodsLike"/>. A year it has no record of counts as empty.
        /// </summary>
        public static List<RouteStatisticsPeriod> PeriodsByYear(RouteStatistics stats, IReadOnlyList<int> pastYearsNewestFirst)
        {
            List<RouteStatisticsPeriod> years = new List<RouteStatisticsPeriod> { stats.Ytd };

            foreach (int year in pastYearsNewestFirst)
                years.Add(stats.Years.FirstOrDefault(p => p.Date.Year == year) ?? new RouteStatisticsPeriod(new DateTime(year, 1, 1)));

            List<RouteStatisticsPeriod> result = new List<RouteStatisticsPeriod> { Sum(years) };
            result.AddRange(years);
            return result;
        }

        /// <summary>Adds up the money of several periods (the statement only needs the money lines).</summary>
        private static RouteStatisticsPeriod Sum(IEnumerable<RouteStatisticsPeriod> periods)
        {
            RouteStatisticsPeriod total = new RouteStatisticsPeriod(GameState.Instance.CurrentDate);

            foreach (RouteStatisticsPeriod period in periods)
            {
                total.AirlinerCosts += period.AirlinerCosts;
                total.FuelCosts += period.FuelCosts;

                foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                    total.ByClass[cabinClass].TicketIncome += period.ByClass[cabinClass].TicketIncome;
            }

            return total;
        }

        // ---- Rows ----

        public static StatementRow Section(string label) =>
            new StatementRow { Key = label, Label = label, Kind = StatementRowKind.Section };

        /// <summary>One folded row for lines that exist in the plan but are not tracked yet.</summary>
        public static StatementRow Untracked(int lineCount) =>
            new StatementRow
            {
                Key = "untracked",
                Label = $"{lineCount} more lines · not tracked yet",
                Kind = StatementRowKind.Untracked
            };

        /// <summary>
        /// A row of money. <paramref name="values"/> is index-aligned with the columns. Subtotal/Total
        /// rows show a positive result in green; every row shows money out in muted red. With
        /// <paramref name="withTrend"/> the completed months (oldest first) become the row's trend line.
        /// </summary>
        public static StatementRow MoneyRow(StatementRowKind kind, string label, IReadOnlyList<string> titles,
            IReadOnlyList<Price> values, bool compact, string count = null, Brush swatch = null, bool withTrend = false)
        {
            bool isResult = kind == StatementRowKind.Subtotal || kind == StatementRowKind.Total;

            List<StatementCell> cells = new List<StatementCell>();
            for (int i = 0; i < values.Count; i++)
                cells.Add(MoneyCell(values[i], compact, isResult, $"{label} · {titles[i]}"));

            List<double> trend = null;
            if (withTrend && values.Count > SummaryColumnCount + 1)
            {
                trend = values.Skip(SummaryColumnCount).Reverse().Select(p => p?.Amount ?? 0).ToList();

                // A flat line says nothing.
                if (trend.Distinct().Count() < 2)
                    trend = null;
            }

            return new StatementRow { Key = label, Label = label, Kind = kind, Count = count, Swatch = swatch, Cells = cells, Trend = trend };
        }

        /// <summary>A row of counts (passengers, seats), grouped with thousands separators.</summary>
        public static StatementRow CountRow(StatementRowKind kind, string label, IReadOnlyList<string> titles,
            IReadOnlyList<double> values, Brush swatch = null)
        {
            List<StatementCell> cells = new List<StatementCell>();
            for (int i = 0; i < values.Count; i++)
            {
                double v = values[i];
                string text = v.ToString("N0", CultureInfo.CurrentCulture);

                cells.Add(Math.Round(v) == 0
                    ? new StatementCell("–", StatementTone.Zero, toolTip: $"{label} · {titles[i]}\n0")
                    : new StatementCell(text, StatementTone.Normal, toolTip: $"{label} · {titles[i]}\n{text}"));
            }

            return new StatementRow { Key = label, Label = label, Kind = kind, Swatch = swatch, Cells = cells };
        }

        /// <summary>A row of percentages. <paramref name="withBar"/> adds the thin 0-100 bar under each value.</summary>
        public static StatementRow PercentRow(StatementRowKind kind, string label, IReadOnlyList<string> titles,
            IReadOnlyList<double> values, bool withBar)
        {
            List<StatementCell> cells = new List<StatementCell>();
            for (int i = 0; i < values.Count; i++)
            {
                double v = values[i];

                if (double.IsNaN(v) || double.IsInfinity(v))
                {
                    cells.Add(new StatementCell("–", StatementTone.Zero));
                    continue;
                }

                string text = $"{v:N0}%";
                cells.Add(new StatementCell(text, StatementTone.Normal, withBar ? v : double.NaN, $"{label} · {titles[i]}\n{v:N1}%"));
            }

            return new StatementRow { Key = label, Label = label, Kind = kind, Cells = cells };
        }

        private static StatementCell MoneyCell(Price price, bool compact, bool isResult, string toolTipTitle)
        {
            Currency currency = price?.Currency ?? Currency.Default;
            double amount = price?.Amount ?? 0;

            // Cents are noise in a grid; the tooltip keeps them.
            string toolTip = $"{toolTipTitle}\n{currency.Format(amount)}";

            if (Math.Round(amount) == 0)
                return new StatementCell("–", StatementTone.Zero, toolTip: toolTip);

            string text = compact ? currency.FormatCompact(amount) : currency.FormatWhole(amount);
            StatementTone tone = amount < 0 ? StatementTone.Negative : (isResult ? StatementTone.Positive : StatementTone.Normal);

            return new StatementCell(text, tone, toolTip: toolTip);
        }

        // ---- Colours ----

        /// <summary>
        /// The colour a cabin class has on every chart on the route page, so a Child row's swatch matches
        /// its chart line. Null if the brush is not in the app's resources (the swatch is then just omitted).
        /// </summary>
        public static Brush ClassSwatch(CabinClass cabinClass)
        {
            string key;
            switch (cabinClass)
            {
                case CabinClass.PremiumEconomy: key = "ChartBrush5"; break;
                case CabinClass.Business: key = "ChartBrush6"; break;
                case CabinClass.First: key = "ChartBrush8"; break;
                default: key = "ChartBrush4"; break;
            }

            return Application.Current?.Resources[key] as Brush;
        }

        public static string ClassLabel(CabinClass cabinClass) =>
            cabinClass == CabinClass.PremiumEconomy ? "Premium Economy" : cabinClass.ToString();
    }
}
