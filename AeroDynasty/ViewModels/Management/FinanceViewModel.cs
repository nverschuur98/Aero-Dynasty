using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Shared;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// The airline-wide income statement, laid out for a StatementTable. Flight lines (ticket income by
    /// class, airliner costs by aircraft type, fuel costs, route result) are the date-matched aggregate of
    /// every owned route's <see cref="RouteStatistics"/>; company lines come from
    /// <see cref="AirlineFinances"/> (only Research is real in v1 - the rest are folded into one
    /// "not tracked yet" row). Monthly columns: YTD | This month | last month | 2 months back ... 12 months
    /// back. Yearly columns: All time | this year so far | the completed years, newest first.
    /// A snapshot - <see cref="Refresh"/> is called every game tick.
    /// </summary>
    public class FinanceViewModel : _BaseViewModel
    {
        // How many company lines the plan has that nothing records yet (staff, loans, leasing, marketing, overhead, landing fees).
        private const int UntrackedCompanyLines = 6;

        private bool _isCompactNumbers;

        private bool _isYearly;

        /// <summary>Monthly (false) or one column per year (true) - the toolbar's Monthly / Yearly toggle.</summary>
        public bool IsYearly
        {
            get => _isYearly;
            private set
            {
                if (_isYearly == value)
                    return;

                _isYearly = value;
                OnPropertyChanged(nameof(IsYearly));
                OnPropertyChanged(nameof(IsMonthly));
            }
        }

        public bool IsMonthly => !_isYearly;

        public ICommand ShowMonthlyCommand { get; }
        public ICommand ShowYearlyCommand { get; }

        public IReadOnlyList<StatementColumn> TableColumns { get; private set; }
        public IReadOnlyList<StatementRow> FinancialTableRows { get; private set; }

        /// <summary>Whole dollars (false) or short "$137K" figures (true) - the toolbar's Full / Compact toggle.</summary>
        public bool IsCompactNumbers
        {
            get => _isCompactNumbers;
            private set
            {
                if (_isCompactNumbers == value)
                    return;

                _isCompactNumbers = value;
                OnPropertyChanged(nameof(IsCompactNumbers));
                OnPropertyChanged(nameof(IsFullNumbers));
            }
        }

        public bool IsFullNumbers => !_isCompactNumbers;

        public ICommand UseFullNumbersCommand { get; }
        public ICommand UseCompactNumbersCommand { get; }

        public FinanceViewModel()
        {
            UseFullNumbersCommand = new RelayCommand(() => SetNumberFormat(false));
            UseCompactNumbersCommand = new RelayCommand(() => SetNumberFormat(true));
            ShowMonthlyCommand = new RelayCommand(() => SetPeriod(false));
            ShowYearlyCommand = new RelayCommand(() => SetPeriod(true));

            BuildTable();
        }

        public void Refresh()
        {
            BuildTable();
            OnPropertyChanged(nameof(TableColumns));
            OnPropertyChanged(nameof(FinancialTableRows));
        }

        private void SetNumberFormat(bool compact)
        {
            IsCompactNumbers = compact;
            Refresh();
        }

        private void SetPeriod(bool yearly)
        {
            IsYearly = yearly;
            Refresh();
        }

        private void BuildTable()
        {
            Airline player = GameData.Instance.UserData.Airline;
            bool compact = _isCompactNumbers;

            List<Route> routes = player == null
                ? new List<Route>()
                : GameData.Instance.Routes.Where(r => r.Owner == player).ToList();

            RouteStatistics agg = RouteStatistics.Aggregate(routes.Select(r => r.RouteStatistics));

            HistorySeries research = player?.Finances[AirlineFinances.ResearchCosts] ?? new HistorySeries();

            // "layout" turns any statistics object (the whole airline, one aircraft type) into one period per
            // column; the research spend is laid out against the same columns.
            List<StatementColumn> columns;
            List<string> titles;
            Func<RouteStatistics, List<RouteStatisticsPeriod>> layout;
            List<Price> researchCosts;

            if (_isYearly)
            {
                int thisYear = GameState.Instance.CurrentDate.Year;
                List<int> years = agg.Years.Select(y => y.Date.Year).Where(y => y < thisYear).Distinct().OrderByDescending(y => y).ToList();

                var set = StatementBuilder.Yearly(years);
                columns = set.Columns;
                titles = set.Titles;
                layout = stats => StatementBuilder.PeriodsByYear(stats, years);

                researchCosts = new List<Price> { new Price(research.LifetimeTotal), new Price(research.Ytd) };
                researchCosts.AddRange(years.Select(y => new Price(research.ValueForYear(y))));
            }
            else
            {
                RouteStatisticsPeriod current = agg.CurrentMonth ?? new RouteStatisticsPeriod(GameState.Instance.CurrentDate);

                // The 12 most recent completed months, NEWEST first - the column order is last month, 2 months back ...
                List<RouteStatisticsPeriod> months = agg.Months
                    .Where(m => m.Date < current.Date)
                    .OrderByDescending(m => m.Date)
                    .Take(12)
                    .ToList();

                var set = StatementBuilder.Monthly(months.Select(m => m.Date).ToList());
                columns = set.Columns;
                titles = set.Titles;
                layout = stats => StatementBuilder.PeriodsLike(stats, months);

                researchCosts = new List<Price> { new Price(research.Ytd), new Price(research.CurrentMonth) };
                researchCosts.AddRange(months.Select(m => new Price(research.ValueForMonth(m.Date))));
            }

            TableColumns = columns;
            List<RouteStatisticsPeriod> periods = layout(agg);

            // Trend lines run over the 12 completed months, so only the monthly view has them.
            bool trend = !_isYearly;

            List<StatementRow> rows = new List<StatementRow>
            {
                StatementBuilder.Section("Flights"),
                StatementBuilder.MoneyRow(StatementRowKind.Parent, "Ticket income", titles, periods.Select(p => p.TicketIncome).ToList(), compact, withTrend: trend)
            };

            foreach (CabinClass cabinClass in CabinClassInfo.AllClasses)
            {
                CabinClass c = cabinClass;
                rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Child, StatementBuilder.ClassLabel(c), titles,
                    periods.Select(p => p.ByClass[c].TicketIncome).ToList(), compact, swatch: StatementBuilder.ClassSwatch(c)));
            }

            rows.AddRange(BuildAirlinerCostRows(player, routes, layout, periods, titles, compact, trend));

            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Line, "Fuel costs", titles, periods.Select(p => p.FuelCosts).ToList(), compact, withTrend: trend));
            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Subtotal, "Route result", titles, periods.Select(p => p.Balance).ToList(), compact, withTrend: trend));

            rows.Add(StatementBuilder.Section("Company"));

            // The parent carries the company-cost total - only Research is real in v1, so it equals that line.
            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Parent, "Company costs", titles, researchCosts, compact, withTrend: trend));
            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Child, "Research costs", titles, researchCosts, compact));
            rows.Add(StatementBuilder.Untracked(UntrackedCompanyLines));

            // Net result and margin per column: the route result plus what was spent on research.
            List<Price> net = new List<Price>();
            List<double> margin = new List<double>();
            for (int i = 0; i < periods.Count; i++)
            {
                Price result = periods[i].Balance + researchCosts[i];
                net.Add(result);

                double income = periods[i].TicketIncome.Amount;
                margin.Add(income > 0 ? result.Amount / income * 100 : 0);
            }

            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Total, "Net result", titles, net, compact, withTrend: trend));
            rows.Add(StatementBuilder.PercentRow(StatementRowKind.Ratio, "Margin", titles, margin, withBar: false));

            FinancialTableRows = rows;
        }

        /// <summary>
        /// "Airliner costs" as a foldable parent with one child per aircraft type, each showing how many of
        /// that type the airline owns (per-airliner detail belongs on the maintenance screen, where age can
        /// be read against cost). Costs come from the schedules' own statistics, so the children add up to
        /// the parent. With no scheduled airliner it is just a plain line.
        /// </summary>
        private static IEnumerable<StatementRow> BuildAirlinerCostRows(Airline player, List<Route> routes,
            Func<RouteStatistics, List<RouteStatisticsPeriod>> layout, List<RouteStatisticsPeriod> periods,
            List<string> titles, bool compact, bool trend)
        {
            List<Price> all = periods.Select(p => p.AirlinerCosts).ToList();

            var byModel = routes
                .SelectMany(r => r.ScheduledFlights)
                .Where(s => s.AssignedAirliner != null)
                .GroupBy(s => s.AssignedAirliner.Model)
                .OrderBy(g => g.Key.Name)
                .ToList();

            if (byModel.Count == 0)
            {
                yield return StatementBuilder.MoneyRow(StatementRowKind.Line, "Airliner costs", titles, all, compact, withTrend: trend);
                yield break;
            }

            yield return StatementBuilder.MoneyRow(StatementRowKind.Parent, "Airliner costs", titles, all, compact, withTrend: trend);

            foreach (var group in byModel)
            {
                RouteStatistics stats = RouteStatistics.Aggregate(group.Select(s => s.Statistics));
                List<Price> values = layout(stats).Select(p => p.AirlinerCosts).ToList();

                int owned = GameData.Instance.Airliners.Count(a => a.Owner == player && a.Model == group.Key);
                yield return StatementBuilder.MoneyRow(StatementRowKind.Child, group.Key.Name, titles, values, compact, count: "×" + owned);
            }
        }
    }
}
