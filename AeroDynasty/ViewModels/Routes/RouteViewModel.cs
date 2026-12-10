using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Routes.Popup;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.RouteViews;
using AeroDynasty.WPF.Views.Shared;

// AeroDynasty.WPF.Views.RouteViews (imported above for TrendSeries/DonutSlice) also has a UI control
// called RouteSchedule, so the model needs naming explicitly.
using RouteSchedule = AeroDynasty.Core.Models.RouteModels.RouteSchedule;

namespace AeroDynasty.ViewModels.Routes
{
    public class RouteViewModel :_BaseViewModel
    {
        // Private vars
        private Route _route;

        // Public vars
        public Route Route
        {
            get => _route;
            set
            {
                _route = value;
                OnPropertyChanged(nameof(Route));
            }
        }

        /// <summary>
        /// Wraps <see cref="Route"/> alone into an ICollectionView, purely so it can be bound to
        /// MapView.Routes for the static route-map preview (which only accepts a collection, not a
        /// single route).
        /// </summary>
        public ICollectionView RouteCollection
        {
            get => CollectionViewSource.GetDefaultView(new List<Route> { Route });
        }

        /// <summary>
        /// Other airlines' routes on the same origin/destination pair, cheapest first - for the
        /// "competitors on this route" comparison. A one-time snapshot like Airport.GetAirports()
        /// (no live CollectionChanged subscription), consistent with how that static query is used
        /// elsewhere in this codebase.
        /// </summary>
        public ICollectionView Competitors
        {
            get
            {
                var competitors = GameData.Instance.Routes
                    .Where(r => r.Owner != Route.Owner && r.Origin == Route.Origin && r.Destination == Route.Destination);
                var view = CollectionViewSource.GetDefaultView(competitors);
                view.SortDescriptions.Add(new SortDescription("TicketPrice.Amount", ListSortDirection.Ascending));
                return view;
            }
        }

        // The three standard statistics periods (see RouteStatistics), exposed as properties since
        // XAML bindings can't call Route.GetMarketShare(Func&lt;...&gt;) directly.
        public double MarketShareLast12Months => Route.GetMarketShare(s => s.Last12Months);
        public double MarketShareCurrentMonth => Route.GetMarketShare(s => s.CurrentMonth);
        public double MarketShareYtd => Route.GetMarketShare(s => s.Ytd);

        // Statistics table/chart data - built once in the constructor (see BuildStatisticsData) and
        // cached, not recomputed on every access like the properties above. TrendSeries.IsVisible is
        // two-way bound to checkboxes and needs a stable instance to toggle, not a fresh one every
        // time a binding re-evaluates.
        private List<RouteStatisticsPeriod> _months; // The 12 most recent *completed* months (current month excluded), chronological
        private RouteStatistics _stats;
        private string _chartKey;
        private bool _chartsRebuilt;
        private RouteStatisticsPeriod _currentPeriod;
        private RouteStatisticsPeriod _ytdPeriod;
        private RouteStatisticsPeriod _last12MonthsPeriod;

        private List<RouteStatisticsPeriod> _tableMonths; // the same months as _months, newest first (table column order)
        private List<string> _tableTitles;                  // tooltip names of the table columns, index-aligned with TableColumns

        public IReadOnlyList<StatementColumn> TableColumns { get; private set; }
        public IReadOnlyList<StatementRow> FinancialTableRows { get; private set; }
        public IReadOnlyList<StatementRow> PassengerTableRows { get; private set; }
        public IReadOnlyList<TrendSeries> FinancialSeries { get; private set; }
        public IReadOnlyList<TrendSeries> PassengerSeries { get; private set; }
        public IReadOnlyList<TrendSeries> DemandCaptureSeries { get; private set; }
        public IReadOnlyList<DonutSlice> FinancialDonutSlices { get; private set; }
        public IReadOnlyList<ClassPricingRow> ClassPricing { get; private set; }

        // Flight-centred panels (added 2026-12-09 with the route page redesign). Built by
        // BuildFlightData, not on every tick - see _flightDataEveryTicks. Each setter raises
        // PropertyChanged itself, since they are replaced as a group, not through Route.
        private string _roundTripsText, _roundTripsCaption, _balanceText, _balanceCaption;
        private string _loadFactorText, _marketShareText, _marketShareCaption, _lockedClassesNote;
        private double _loadFactorProgress = double.NaN, _marketShareProgress = double.NaN;
        private Brush _balanceBrush;
        private IReadOnlyList<TimetableItem> _timetableItems = new List<TimetableItem>();
        private IDictionary<DayOfWeek, string> _timetableDayCaptions = new Dictionary<DayOfWeek, string>();
        private IReadOnlyList<ClassPricingRow> _pricedClasses = new List<ClassPricingRow>();
        private IReadOnlyList<CabinShareRow> _shareRows = new List<CabinShareRow>();
        private IReadOnlyList<BarSegment> _shareLegend = new List<BarSegment>();

        public string RoundTripsText { get => _roundTripsText; private set { _roundTripsText = value; OnPropertyChanged(nameof(RoundTripsText)); } }
        public string RoundTripsCaption { get => _roundTripsCaption; private set { _roundTripsCaption = value; OnPropertyChanged(nameof(RoundTripsCaption)); } }
        public string BalanceText { get => _balanceText; private set { _balanceText = value; OnPropertyChanged(nameof(BalanceText)); } }
        public string BalanceCaption { get => _balanceCaption; private set { _balanceCaption = value; OnPropertyChanged(nameof(BalanceCaption)); } }
        public Brush BalanceBrush { get => _balanceBrush; private set { _balanceBrush = value; OnPropertyChanged(nameof(BalanceBrush)); } }
        public string LoadFactorText { get => _loadFactorText; private set { _loadFactorText = value; OnPropertyChanged(nameof(LoadFactorText)); } }
        public double LoadFactorProgress { get => _loadFactorProgress; private set { _loadFactorProgress = value; OnPropertyChanged(nameof(LoadFactorProgress)); } }
        public string MarketShareText { get => _marketShareText; private set { _marketShareText = value; OnPropertyChanged(nameof(MarketShareText)); } }
        public double MarketShareProgress { get => _marketShareProgress; private set { _marketShareProgress = value; OnPropertyChanged(nameof(MarketShareProgress)); } }
        public string MarketShareCaption { get => _marketShareCaption; private set { _marketShareCaption = value; OnPropertyChanged(nameof(MarketShareCaption)); } }

        /// <summary>Every scheduled round trip as two timetable blocks (outbound + return), coloured by its load.</summary>
        public IReadOnlyList<TimetableItem> TimetableItems { get => _timetableItems; private set { _timetableItems = value; OnPropertyChanged(nameof(TimetableItems)); OnPropertyChanged(nameof(HasFlights)); } }
        public IDictionary<DayOfWeek, string> TimetableDayCaptions { get => _timetableDayCaptions; private set { _timetableDayCaptions = value; OnPropertyChanged(nameof(TimetableDayCaptions)); } }
        public bool HasFlights => _timetableItems != null && _timetableItems.Count > 0;

        /// <summary>The cabins this route offers, for the pricing gauges (a switched-off cabin has nothing to show).</summary>
        public IReadOnlyList<ClassPricingRow> PricedClasses { get => _pricedClasses; private set { _pricedClasses = value; OnPropertyChanged(nameof(PricedClasses)); } }
        public string LockedClassesNote { get => _lockedClassesNote; private set { _lockedClassesNote = value; OnPropertyChanged(nameof(LockedClassesNote)); } }

        /// <summary>One stacked bar per offered cabin: who carried the passengers over the last 12 months.</summary>
        public IReadOnlyList<CabinShareRow> ShareRows { get => _shareRows; private set { _shareRows = value; OnPropertyChanged(nameof(ShareRows)); } }
        public IReadOnlyList<BarSegment> ShareLegend { get => _shareLegend; private set { _shareLegend = value; OnPropertyChanged(nameof(ShareLegend)); } }

        // Command and event binding
        public ICommand EditRouteCommand { get; }
        public ICommand DeleteRouteCommand { get; }
        public ICommand OpenAddAirlinerCommand { get; }
        public ICommand RemoveAirlinerCommand { get; }
        public ICommand OpenScheduleCommand { get; }
        public ICommand OpenAirportCommand { get; }
        public event Action CloseRequest;
        public event Action<Airport> AirportOpenRequest;

        // Constructor
        public RouteViewModel(Route route)
        {
            Route = route;

            // Bind commands
            EditRouteCommand = new RelayCommand(EditRoute);
            DeleteRouteCommand = new RelayCommand(DeleteRoute);
            OpenAddAirlinerCommand = new RelayCommand(OpenAddAirliner);
            RemoveAirlinerCommand = new RelayCommand(RemoveAirliner);
            OpenScheduleCommand = new RelayCommand(OpenSchedule);
            OpenAirportCommand = new RelayCommand(OpenAirport);

            BuildStatisticsData();
            BuildFlightData();
        }

        // Private funcs

        /// <summary>
        /// Builds the tables/charts once from a single snapshot of Route.RouteStatistics - same
        /// "snapshot as of when the page opened" limitation the rest of this page's financial
        /// bindings already have (see ui_components.md's "Route detail page redesign" section).
        /// </summary>
        private void BuildStatisticsData()
        {
            RouteStatistics stats = Route.RouteStatistics;
            _stats = stats;

            _currentPeriod = stats.CurrentMonth;
            _ytdPeriod = stats.Ytd;
            _last12MonthsPeriod = stats.Last12Months;

            // The 12 most recent *completed* months, oldest first - excludes the current,
            // still-in-progress month (see RouteStatistics.Last12Months, which this mirrors).
            _months = stats.Months
                .Where(m => m.Date < _currentPeriod.Date)
                .OrderByDescending(m => m.Date)
                .Take(12)
                .OrderBy(m => m.Date)
                .ToList();

            // The tables read YTD | This month | last month | 2 months back ... 12 months back, i.e. the
            // completed months NEWEST first (the charts above keep _months oldest first).
            _tableMonths = _months.AsEnumerable().Reverse().ToList();
            var columnSet = StatementBuilder.Monthly(_tableMonths.Select(m => m.Date).ToList());
            TableColumns = columnSet.Columns;
            _tableTitles = columnSet.Titles;

            FinancialTableRows = BuildFinancialRows();
            PassengerTableRows = BuildPassengerRows();

            // The chart series and the donut only contain COMPLETED months, so they only change when a month
            // completes or the route's cabins change. Rebuilding them on every tick replaced the legend's
            // check boxes under the mouse, so a click often landed on a box that had just been swapped out -
            // worse the faster the game ran, since faster means more rebuilds per second.
            string chartKey = BuildChartKey();
            _chartsRebuilt = chartKey != _chartKey || FinancialSeries == null;

            if (_chartsRebuilt)
            {
                FinancialSeries = BuildFinancialSeries();
                PassengerSeries = BuildPassengerSeries();
                FinancialDonutSlices = BuildFinancialDonutSlices();
                DemandCaptureSeries = BuildDemandCaptureSeries();
                _chartKey = chartKey;
            }

            ClassPricing = BuildClassPricing();
        }

        /// <summary>What the chart series depend on: the latest completed month and which cabins are switched on.</summary>
        private string BuildChartKey()
        {
            string lastMonth = _months.Count > 0 ? _months[_months.Count - 1].Date.ToString("yyyyMM") : "none";
            string cabins = string.Concat(CabinClassInfo.AllClasses.Select(c => Route.IsClassEnabled(c) ? "1" : "0"));

            return $"{lastMonth}|{_months.Count}|{cabins}";
        }

        /// <summary>
        /// One period per table column, in column order: YTD, this month, then the completed months
        /// newest first (see <see cref="StatementBuilder.Monthly"/>).
        /// </summary>
        private List<RouteStatisticsPeriod> TablePeriods()
        {
            List<RouteStatisticsPeriod> periods = new List<RouteStatisticsPeriod> { _ytdPeriod, _currentPeriod };
            periods.AddRange(_tableMonths);
            return periods;
        }

        // The route page tables use the compact density and short figures ($31.3K) so all 14 columns fit the card.
        private const bool _compactTables = true;

        private List<StatementRow> BuildFinancialRows()
        {
            List<RouteStatisticsPeriod> periods = TablePeriods();

            List<StatementRow> rows = new List<StatementRow>
            {
                StatementBuilder.MoneyRow(StatementRowKind.Parent, "Ticket income", _tableTitles, periods.Select(p => p.TicketIncome).ToList(), _compactTables)
            };

            rows.AddRange(BuildEnabledClassRows(c => StatementBuilder.MoneyRow(StatementRowKind.Child, FormatClassLabel(c), _tableTitles,
                periods.Select(p => p.ByClass[c].TicketIncome).ToList(), _compactTables, swatch: StatementBuilder.ClassSwatch(c))));

            rows.AddRange(BuildAirlinerCostRows(periods));

            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Line, "Fuel costs", _tableTitles, periods.Select(p => p.FuelCosts).ToList(), _compactTables));
            rows.Add(StatementBuilder.MoneyRow(StatementRowKind.Total, "Balance", _tableTitles, periods.Select(p => p.Balance).ToList(), _compactTables));
            rows.Add(StatementBuilder.PercentRow(StatementRowKind.Ratio, "Margin", _tableTitles, periods.Select(p => p.Margin).ToList(), withBar: false));

            return rows;
        }

        /// <summary>
        /// "Airliner costs" as a foldable parent with one child per airliner flying this route (model and
        /// registration), each from its own schedules' statistics so the children add up to the parent.
        /// With no airliner scheduled it is a plain line.
        /// </summary>
        private IEnumerable<StatementRow> BuildAirlinerCostRows(List<RouteStatisticsPeriod> periods)
        {
            List<Price> all = periods.Select(p => p.AirlinerCosts).ToList();

            var byAirliner = Route.ScheduledFlights
                .Where(s => s.AssignedAirliner != null)
                .GroupBy(s => s.AssignedAirliner)
                .OrderBy(g => g.Key.Registration.ReturnValue)
                .ToList();

            if (byAirliner.Count == 0)
            {
                yield return StatementBuilder.MoneyRow(StatementRowKind.Line, "Airliner costs", _tableTitles, all, _compactTables);
                yield break;
            }

            yield return StatementBuilder.MoneyRow(StatementRowKind.Parent, "Airliner costs", _tableTitles, all, _compactTables);

            foreach (var group in byAirliner)
            {
                RouteStatistics stats = RouteStatistics.Aggregate(group.Select(s => s.Statistics));
                List<Price> values = StatementBuilder.PeriodsLike(stats, _tableMonths).Select(p => p.AirlinerCosts).ToList();
                string label = $"{group.Key.Model.Name} · {group.Key.Registration.ReturnValue}";

                yield return StatementBuilder.MoneyRow(StatementRowKind.Child, label, _tableTitles, values, _compactTables);
            }
        }

        /// <summary>
        /// One child row per class this route currently offers (see Route.IsClassEnabled) - a class the
        /// player hasn't turned on yet always has all-zero stats, so showing its row here would be pure
        /// noise (unlike the Pricing panel above, which deliberately shows every class, dimmed, since
        /// its whole purpose is to show what's offered vs not).
        /// </summary>
        private IEnumerable<StatementRow> BuildEnabledClassRows(Func<CabinClass, StatementRow> build)
        {
            foreach (CabinClass cabinClass in CabinClassInfo.AllClasses)
            {
                if (!Route.IsClassEnabled(cabinClass))
                    continue;

                yield return build(cabinClass);
            }
        }

        private List<StatementRow> BuildPassengerRows()
        {
            List<RouteStatisticsPeriod> periods = TablePeriods();

            List<StatementRow> rows = new List<StatementRow>
            {
                StatementBuilder.CountRow(StatementRowKind.Parent, "Passengers", _tableTitles, periods.Select(p => (double)p.Passengers).ToList())
            };

            rows.AddRange(BuildEnabledClassRows(c => StatementBuilder.CountRow(StatementRowKind.Child, FormatClassLabel(c), _tableTitles,
                periods.Select(p => (double)p.ByClass[c].Passengers).ToList(), swatch: StatementBuilder.ClassSwatch(c))));

            rows.Add(StatementBuilder.CountRow(StatementRowKind.Line, "Available seats", _tableTitles, periods.Select(p => (double)p.AvailableSeats).ToList()));
            rows.Add(StatementBuilder.PercentRow(StatementRowKind.Ratio, "Filling %", _tableTitles, periods.Select(p => p.FillingPercentage).ToList(), withBar: true));

            // Market Share needs a per-month value too, computed via the same GetMarketShare(period)
            // method as the current-month/YTD figures elsewhere on this page, just called once per
            // column here instead of once for a single period.
            List<double> marketShare = new List<double> { MarketShareYtd, MarketShareCurrentMonth };
            marketShare.AddRange(_tableMonths
                .Select(m => Route.GetMarketShare(s => s.Months.FirstOrDefault(x => x.Date == m.Date) ?? m)));

            rows.Add(StatementBuilder.PercentRow(StatementRowKind.Ratio, "Market share", _tableTitles, marketShare, withBar: true));

            return rows;
        }

        // One chart brush per CabinClass's sub-series, shared by Financial/Passenger/DemandCapture -
        // keeps a class the same color across every chart on the page.
        private static readonly Dictionary<CabinClass, string> _classBrushKeys = new Dictionary<CabinClass, string>
        {
            { CabinClass.Economy, "ChartBrush4" },
            { CabinClass.PremiumEconomy, "ChartBrush5" },
            { CabinClass.Business, "ChartBrush6" },
            { CabinClass.First, "ChartBrush8" },
        };

        private List<TrendSeries> BuildFinancialSeries()
        {
            // Materialized with ToList() rather than left as lazy IEnumerables - MultiTrendChart
            // redraws (and re-enumerates every visible series' Values) on every resize and every
            // checkbox toggle, so a lazy series here would mean e.g. Market Share's GameData query
            // below re-running on every one of those redraws instead of once.
            List<TrendSeries> series = new List<TrendSeries>
            {
                new TrendSeries("Balance", GetBrush("ChartBrush1"), _months.Select(m => (m.Date, m.Balance.Amount)).ToList(), isVisible: true),
            };

            series.AddRange(BuildEnabledClassSeries("Ticket Income", cabinClass => _months.Select(m => (m.Date, m.ByClass[cabinClass].TicketIncome.Amount)).ToList()));

            series.Add(new TrendSeries("Airliner Costs", GetBrush("ChartBrush7"), _months.Select(m => (m.Date, m.AirlinerCosts.Amount)).ToList(), isVisible: false));
            series.Add(new TrendSeries("Fuel Costs", GetBrush("ChartBrush10"), _months.Select(m => (m.Date, m.FuelCosts.Amount)).ToList(), isVisible: false));

            return series;
        }

        /// <summary>
        /// One sub-series per class this route currently offers (see Route.IsClassEnabled) - same
        /// "skip classes nobody's turned on" reasoning as BuildEnabledClassRows, applied to the charts.
        /// </summary>
        private IEnumerable<TrendSeries> BuildEnabledClassSeries(string namePrefix, Func<CabinClass, List<(DateTime Date, double Value)>> values, bool isPercentage = false)
        {
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                if (!Route.IsClassEnabled(cabinClass))
                    continue;

                yield return new TrendSeries($"{namePrefix} ({FormatClassLabel(cabinClass)})", GetBrush(_classBrushKeys[cabinClass]), values(cabinClass), isPercentage: isPercentage, isVisible: false, isSubSeries: true);
            }
        }

        private List<TrendSeries> BuildPassengerSeries()
        {
            List<TrendSeries> series = new List<TrendSeries>
            {
                new TrendSeries("Total Passengers", GetBrush("ChartBrush1"), _months.Select(m => (m.Date, (double)m.Passengers)).ToList(), isVisible: true),
            };

            series.AddRange(BuildEnabledClassSeries("Passengers", cabinClass => _months.Select(m => (m.Date, (double)m.ByClass[cabinClass].Passengers)).ToList()));

            series.Add(new TrendSeries("Filling %", GetBrush("ChartBrush7"), _months.Select(m => (m.Date, m.FillingPercentage)).ToList(), isPercentage: true, isVisible: false));
            series.Add(new TrendSeries("Market Share %", GetBrush("ChartBrush10"), _months.Select(m => (m.Date, Route.GetMarketShare(s => s.Months.FirstOrDefault(x => x.Date == m.Date) ?? m))).ToList(), isPercentage: true, isVisible: false));

            return series;
        }

        private List<TrendSeries> BuildDemandCaptureSeries()
        {
            List<TrendSeries> series = new List<TrendSeries>
            {
                new TrendSeries("Demand Captured", GetBrush("ChartBrush1"), _months.Select(m => (m.Date, m.AverageDemandCapture)).ToList(), isPercentage: true, isVisible: true),
            };

            series.AddRange(BuildEnabledClassSeries("Demand Captured", cabinClass => _months.Select(m => (m.Date, m.ByClass[cabinClass].AverageDemandCapture)).ToList(), isPercentage: true));

            return series;
        }

        /// <summary>
        /// Read-only rows for the Pricing panel's per-class summary (see ClassPricingRow) - not
        /// two-way bound, editing an existing route isn't wired up yet (see ClassPricingRow's own doc
        /// comment).
        /// </summary>
        private List<ClassPricingRow> BuildClassPricing()
        {
            var rows = new List<ClassPricingRow>();

            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                rows.Add(new ClassPricingRow
                {
                    Label = FormatClassLabel(cabinClass),
                    IsEnabled = Route.IsClassEnabled(cabinClass),
                    Price = Route.GetTicketPrice(cabinClass).ToString(),
                    TargetPrice = Route.GetTargetTicketPrice(cabinClass).ToString(),
                    DemandCaptured = Route.IsClassEnabled(cabinClass) ? $"{Route.GetDemandMultiplier(cabinClass):P0}" : "-",
                    Code = CabinClassInfo.Code(cabinClass),
                    CurrentValue = Route.GetTicketPrice(cabinClass).Amount,
                    MarketValue = Route.GetTargetTicketPrice(cabinClass).Amount,
                    MarketText = "market " + Route.GetTargetTicketPrice(cabinClass).ToString()
                });
            }

            return rows;
        }

        /// <summary>"PremiumEconomy" -> "Premium Economy" - CabinClass's own ToString() has no spaces.</summary>
        private static string FormatClassLabel(CabinClass cabinClass) => cabinClass == CabinClass.PremiumEconomy ? "Premium Economy" : cabinClass.ToString();

        private List<DonutSlice> BuildFinancialDonutSlices()
        {
            return new List<DonutSlice>
            {
                new DonutSlice("Ticket Income (Economy)", _last12MonthsPeriod.TicketIncome.Amount, GetBrush("IncomeBrush")),
                new DonutSlice("Airliner Costs", Math.Abs(_last12MonthsPeriod.AirlinerCosts.Amount), GetBrush("ExpenseBrush")),
                new DonutSlice("Fuel Costs", Math.Abs(_last12MonthsPeriod.FuelCosts.Amount), GetBrush("ExpenseColorD10")),
            };
        }

        /// <summary>
        /// Resolves an app-level color/brush resource from code (Colors.xaml is merged into
        /// App.Resources) - accepts either an already-a-Brush key (e.g. "AccentBrush") or a raw
        /// Color key (e.g. "ExpenseColorD10", which has no matching pre-declared Brush), mirroring
        /// MapView's TierBrush helper for the same "shade family without a Brush for every shade"
        /// situation.
        /// </summary>
        private static Brush GetBrush(string resourceKey)
        {
            object resource = Application.Current.Resources[resourceKey];

            if (resource is Color color)
                return new SolidColorBrush(color);

            return (Brush)resource;
        }

        // Rebuilding the flight-centred PANELS (timetable, pricing gauges, market share) walks every scheduled
        // round trip and every competitor's statistics, so Refresh() (called once per simulated day) only does
        // it every this-many calls. The headline cards are rebuilt on every call (BuildHeadlineCards).
        // The planner and price popups force it through RefreshFlightData() when they close, so a
        // change the player just made never waits for the next weekly rebuild.
        private const int _flightDataEveryTicks = 7;
        private int _refreshCount;

        // Load colouring for timetable blocks: green / gold / coral, grey while a round trip has no data yet.
        private const double _goodLoad = 75;
        private const double _fairLoad = 60;

        // Competitor colours in the market-share bars (the player's own airline is always the accent colour).
        private static readonly string[] _competitorBrushKeys = { "ChartBrush6", "ChartBrush7", "ChartBrush8", "ChartBrush9", "ChartBrush10" };

        /// <summary>Rebuilds the KPI cards, the flights timetable, the pricing gauges and the market-share bars now.</summary>
        public void RefreshFlightData()
        {
            // The planner/price popups can change which round trips and cabins exist, which changes the
            // history the charts sum, so force them to rebuild too.
            _chartKey = null;
            Refresh();
            BuildFlightPanels();
        }

        private void BuildFlightData()
        {
            BuildHeadlineCards();
            BuildFlightPanels();
        }

        /// <summary>
        /// The four headline cards. Cheap (it reuses the statistics BuildStatisticsData just aggregated) and
        /// what the player watches while passengers come in, so Refresh() calls it on every tick.
        /// </summary>
        private void BuildHeadlineCards()
        {
            // None of these restart from zero on the 1st: money is a rolling 30 days (estimated from the
            // monthly buckets, see RouteStatistics.EstimateBalanceLast30Days), the ratios are taken over the
            // previous month plus this month so far (RouteStatistics.RecentMonths).
            double rolling = _stats.EstimateBalanceLast30Days();

            BalanceText = new AeroDynasty.Core.Models.Core.Price(rolling).ToString();
            BalanceBrush = ThemeBrushes.Get(rolling >= 0 ? "IncomeBrush" : "ExpenseBrush");
            BalanceCaption = "estimated from monthly figures";

            double load = _stats.RecentMonths.FillingPercentage;
            bool hasLoad = !double.IsNaN(load) && !double.IsInfinity(load);
            LoadFactorText = hasLoad ? $"{load:N0}%" : "-";
            LoadFactorProgress = hasLoad ? load : double.NaN;

            double share = Route.GetMarketShare(s => s.RecentMonths);
            int competitors = RouteMarketAnalysis.GetCompetitorRoutes(Route).Select(r => r.Owner).Distinct().Count();
            MarketShareText = $"{share:N0}%";
            MarketShareProgress = share;
            MarketShareCaption = competitors == 0 ? "no competitors" : competitors == 1 ? "vs 1 competitor" : $"vs {competitors} competitors";

            int roundTrips = Route.ScheduledFlights.Count;
            int seats = CabinClassInfo.AllClasses.Sum(c => RouteMarketAnalysis.GetWeeklySeats(Route, c));
            RoundTripsText = roundTrips.ToString("N0");
            RoundTripsCaption = $"{roundTrips * 2:N0} flights, {seats:N0} seats a week";

        }

        /// <summary>The heavier panels: the timetable, the pricing gauges and the market-share bars.</summary>
        private void BuildFlightPanels()
        {
            BuildTimetable();
            BuildPricingPanel();
            BuildShareRows();
        }

        private void BuildTimetable()
        {
            List<TimetableItem> items = new List<TimetableItem>();
            Dictionary<DayOfWeek, int> perDay = new Dictionary<DayOfWeek, int>();

            foreach (RouteSchedule schedule in Route.ScheduledFlights)
            {
                // Load is tracked per round trip (both legs together), so both legs share one colour.
                // The previous month plus this month so far, not CurrentMonth: a schedule's own CurrentMonth is
                // missing until one of its legs first flies in a new month, and empty on the 1st anyway.
                double load = schedule.Statistics.RecentMonths.FillingPercentage;
                bool hasLoad = !double.IsNaN(load) && !double.IsInfinity(load);
                Brush fill = LoadBrush(hasLoad ? load : double.NaN);
                string loadText = hasLoad ? $"{load:N0}%" : "no data yet";

                items.Add(TimetableLeg(schedule.Outbound, fill, hasLoad ? $"{load:N0}%" : null, loadText));
                items.Add(TimetableLeg(schedule.Inbound, fill, hasLoad ? $"{load:N0}%" : null, loadText));

                perDay.TryGetValue(schedule.Outbound.DepartureDay, out int count);
                perDay[schedule.Outbound.DepartureDay] = count + 1;
            }

            TimetableDayCaptions = perDay.ToDictionary(
                kv => kv.Key,
                kv => kv.Value == 1 ? "1 round trip" : $"{kv.Value} round trips");
            TimetableItems = items;
        }

        private TimetableItem TimetableLeg(RouteLeg leg, Brush fill, string loadShort, string loadLong)
        {
            string time = ScheduleFormatting.Clock(leg.DepartureTime);

            return new TimetableItem
            {
                Day = leg.DepartureDay,
                StartMinutes = leg.DepartureTime.TotalMinutes,
                DurationMinutes = leg.FlightDuration.TotalMinutes,
                Fill = fill,
                // Overflow is simply clipped by the block, so a long name on a small block just shows its start.
                Text = $"{time} {leg.Origin.ICAO}-{leg.Destination.ICAO}" + (loadShort != null ? " " + loadShort : string.Empty),
                ToolTipText = $"{leg.Origin.ICAO}-{leg.Destination.ICAO}, {ScheduleFormatting.Duration(leg.FlightDuration)}, {leg.AssignedAirliner.Registration.ReturnValue}\n"
                              + $"Departs {time}. Load over the last month (average for the whole round trip): {loadLong}."
            };
        }

        private static Brush LoadBrush(double load)
        {
            if (double.IsNaN(load))
                return ThemeBrushes.Get("ControlBorderBrush");

            if (load >= _goodLoad)
                return ThemeBrushes.Get("IncomeColor", 0.7);

            return load >= _fairLoad ? ThemeBrushes.Get("WarningColor", 0.6) : ThemeBrushes.Get("AccentColor", 0.6);
        }

        private void BuildPricingPanel()
        {
            PricedClasses = ClassPricing.Where(r => r.IsEnabled).ToList();

            List<string> locked = CabinClassInfo.AllClasses
                .Where(c => c != CabinClass.Economy && !Route.Owner.UnlockedCabinClasses.Contains(c))
                .Select(CabinClassInfo.Label)
                .ToList();

            LockedClassesNote = locked.Count == 0
                ? null
                : string.Join(" and ", locked) + (locked.Count == 1 ? " is" : " are") + " locked until researched.";
        }

        private void BuildShareRows()
        {
            Airline owner = Route.Owner;
            List<Airline> rivals = RouteMarketAnalysis.GetCompetitorRoutes(Route).Select(r => r.Owner).Distinct().ToList();

            Dictionary<Airline, Brush> brushes = new Dictionary<Airline, Brush> { { owner, ThemeBrushes.Get("AccentBrush") } };
            for (int i = 0; i < rivals.Count; i++)
                brushes[rivals[i]] = ThemeBrushes.Get(_competitorBrushKeys[i % _competitorBrushKeys.Length]);

            List<CabinShareRow> rows = new List<CabinShareRow>();

            foreach (CabinClass cabin in CabinClassInfo.AllClasses.Where(c => Route.IsClassEnabled(c)))
            {
                IReadOnlyList<(Airline Airline, int Passengers)> carried = RouteMarketAnalysis.GetPassengersByAirline(Route, s => s.Last12Months, cabin);
                int total = carried.Sum(c => c.Passengers);

                rows.Add(new CabinShareRow
                {
                    Label = $"{CabinClassInfo.Label(cabin)} ({CabinClassInfo.Code(cabin)})",
                    HasData = total > 0,
                    Segments = carried
                        .Where(c => c.Passengers > 0)
                        .Select(c => new BarSegment(c.Passengers, brushes[c.Airline], $"{c.Passengers * 100.0 / total:0}%", c.Airline.Name)
                        {
                            ToolTipText = $"{c.Airline.Name}: {c.Passengers:N0} passengers, last 12 months"
                        })
                        .ToList()
                });
            }

            ShareRows = rows;
            ShareLegend = brushes.Select(b => new BarSegment(1, b.Value, null, b.Key.Name)).ToList();
        }

        // Public funcs

        /// <summary>
        /// Re-pulls this page's data from Route.RouteStatistics and re-raises PropertyChanged for
        /// everything derived from it, so the page reflects the game's daily/monthly simulation as it
        /// runs instead of staying frozen at whatever it looked like when the page was opened (see
        /// BuildStatisticsData's doc comment). Called by RouteView's code-behind on every GameState
        /// tick while this page is on screen.
        ///
        /// Re-raising PropertyChanged(nameof(Route)) (rather than adding INotifyPropertyChanged
        /// throughout Route/RouteStatistics/RouteStatisticsPeriod) is what makes the metric cards'
        /// deep-path bindings (e.g. "Route.RouteStatistics.CurrentMonth.FillingPercentage") re-pull a
        /// fresh value - WPF rebuilds a PropertyPath binding's whole listener chain the moment its
        /// first segment changes, even though the Route reference itself didn't.
        /// </summary>
        public void Refresh()
        {
            // FinancialSeries/PassengerSeries/DemandCaptureSeries carry two-way-bound IsVisible
            // checkbox state (see TrendSeries' doc comment) - rebuilding them from scratch would
            // silently reset any box the user had ticked, so their visibility is snapshotted here and
            // reapplied by matching series Name once the fresh lists exist.
            Dictionary<string, bool> visibility = FinancialSeries
                .Concat(PassengerSeries)
                .Concat(DemandCaptureSeries)
                .ToDictionary(s => s.Name, s => s.IsVisible);

            BuildStatisticsData();

            // The headline cards follow every tick; only the heavier panels wait for the weekly rebuild.
            BuildHeadlineCards();

            _refreshCount++;
            if (_refreshCount % _flightDataEveryTicks == 0)
                BuildFlightPanels();

            foreach (TrendSeries series in FinancialSeries.Concat(PassengerSeries).Concat(DemandCaptureSeries))
            {
                if (visibility.TryGetValue(series.Name, out bool wasVisible))
                    series.IsVisible = wasVisible;
            }

            OnPropertyChanged(nameof(Route));
            OnPropertyChanged(nameof(RouteCollection));
            OnPropertyChanged(nameof(Competitors));
            OnPropertyChanged(nameof(MarketShareLast12Months));
            OnPropertyChanged(nameof(MarketShareCurrentMonth));
            OnPropertyChanged(nameof(MarketShareYtd));
            OnPropertyChanged(nameof(TableColumns));
            OnPropertyChanged(nameof(FinancialTableRows));
            OnPropertyChanged(nameof(PassengerTableRows));
            if (_chartsRebuilt)
            {
                OnPropertyChanged(nameof(FinancialSeries));
                OnPropertyChanged(nameof(PassengerSeries));
                OnPropertyChanged(nameof(DemandCaptureSeries));
                OnPropertyChanged(nameof(FinancialDonutSlices));
            }
            OnPropertyChanged(nameof(ClassPricing));
        }

        // Command handling
        private void EditRoute()
        {
            // A popup, not a full-page navigation like the create-route flow - Origin/Destination
            // never change once a route exists, so all there is to edit is each cabin's on/off and
            // price (see RoutePricesViewModel's doc comment).
            var popupContent = new RoutePricesViewModel(Route);
            popupContent.CloseRequest += () =>
            {
                ModalService.Instance.Close();
                RefreshFlightData();
            };
            ModalService.Instance.Show("Adjust prices - " + Route.Name, popupContent, isLarge: true);
        }

        /// <summary>
        /// Standard table-row action pattern: destructive actions always confirm via modal before
        /// acting, using the shared ConfirmationViewModel - same as RemoveAirliner below.
        /// </summary>
        private void DeleteRoute()
        {
            ModalService.Instance.Show(
                "Delete route",
                new ConfirmationViewModel(
                    $"Delete the route {Route.Name}? Every assigned airliner and its scheduled flights on this route will also be removed.",
                    ConfirmDeleteRoute,
                    confirmLabel: "Delete"));
        }

        private void ConfirmDeleteRoute()
        {
            // Unassign every airliner - this also clears their scheduled flights on this route
            foreach (Airliner airliner in Route.AssignedAirliners.ToList())
            {
                Route.RemoveAirliner(airliner);
            }

            // Remove the route
            GameData.Instance.Routes.Remove(Route);

            // Raise the event to delete the route
            CloseRequest?.Invoke();
        }

        private void OpenAirport(object parameter)
        {
            if (parameter is Airport selectedAirport)
                AirportOpenRequest?.Invoke(selectedAirport);
        }

        private void OpenAddAirliner()
        {
            var popupContent = new AddAirlinerToRoutePopupViewModel(Route);
            popupContent.AssignAirlinerRequest += AssignAirliner;
            popupContent.CloseRequest += ModalService.Instance.Close;
            ModalService.Instance.Show("Assign airliner to route " + Route.Name, popupContent);
        }

        /// <summary>
        /// Standard table-row action pattern: destructive actions always confirm via modal before
        /// acting, using the shared ConfirmationViewModel rather than each screen building its own.
        /// </summary>
        private void RemoveAirliner(object parameter)
        {
            if (!(parameter is Airliner airliner))
                return;

            ModalService.Instance.Show(
                "Remove airliner",
                new ConfirmationViewModel(
                    $"Remove {airliner.Registration.ReturnValue} from this route? Its scheduled flights on this route will also be removed.",
                    () => Route.RemoveAirliner(airliner),
                    confirmLabel: "Remove"));
        }

        /// <summary>
        /// Opens the route planner (pick an airliner, choose days and a departure time, add round trips),
        /// pre-selecting whichever airliner's row the button was clicked on for convenience. A large
        /// modal; closing it refreshes this page since the planner may have changed the schedule.
        /// </summary>
        private void OpenSchedule(object parameter)
        {
            Airliner preselected = parameter as Airliner;

            var planner = new RoutePlannerViewModel(Route, preselected);
            planner.CloseRequest += () =>
            {
                ModalService.Instance.Close();
                RefreshFlightData();
            };

            ModalService.Instance.Show("Plan round trips - " + Route.Name, planner, isLarge: true);
        }

        // Event handling
        private void AssignAirliner(Airliner airliner)
        {
            Route.AssignAirliner(airliner);
        }

    }
}
