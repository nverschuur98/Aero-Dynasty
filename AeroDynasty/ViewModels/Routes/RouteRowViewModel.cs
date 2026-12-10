using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One route's row in the routes overview: its headline numbers worked out once and cached here, so
    /// the list binds to plain properties instead of the old table's habit of re-aggregating
    /// <c>Route.RouteStatistics</c> several times per row per tick. The row object lives as long as the
    /// route does and is updated in place (so the list never swaps rows out from under the mouse).
    ///
    /// Two update speeds, mirroring the route page: <see cref="UpdateLight"/> (own statistics only, cheap;
    /// every simulated day) and <see cref="UpdateHeavy"/> (market share and seats-versus-demand, which
    /// need competitors' statistics and the demand table; about weekly).
    /// </summary>
    public class RouteRowViewModel : _BaseViewModel
    {
        // A route below this load (previous month + this month so far) gets a "Low load" tag.
        private const double LowLoad = 60;
        private const double GoodLoad = 75;

        // Private vars
        private readonly Dictionary<CabinClass, double> _classLoads = new Dictionary<CabinClass, double>();
        private bool _oversupplied;
        private int _roundTrips;
        private double _loadValue = double.NaN;
        private double _balance;
        private double _margin12 = double.NaN;
        private string _roundTripsText, _loadText, _classLoadText, _classLoadTooltip, _shareText, _balanceText;
        private Brush _balanceBrush, _trendBrush, _edgeBrush;
        private IReadOnlyList<BarSegment> _loadSegments = new List<BarSegment>();
        private IReadOnlyList<double> _trend = new List<double>();
        private IReadOnlyList<RouteFlag> _flags = new List<RouteFlag>();

        // Public vars
        public Route Route { get; }

        /// <summary>"EHAM-EGCR".</summary>
        public string Code => Route.Origin.ICAO + "-" + Route.Destination.ICAO;

        /// <summary>"Amsterdam to Cardiff" (the airport's town where it has one, its name otherwise).</summary>
        public string Names => Place(Route.Origin) + " to " + Place(Route.Destination);

        public string DistanceText => $"{Route.Distance:N0} km";

        public int RoundTrips => _roundTrips;
        public string RoundTripsText { get => _roundTripsText; private set => Set(ref _roundTripsText, value, nameof(RoundTripsText)); }

        /// <summary>Filling percentage over the previous month plus this month so far; NaN until the route has flown.</summary>
        public double LoadValue => _loadValue;
        public string LoadText { get => _loadText; private set => Set(ref _loadText, value, nameof(LoadText)); }
        public IReadOnlyList<BarSegment> LoadSegments { get => _loadSegments; private set => Set(ref _loadSegments, value, nameof(LoadSegments)); }

        /// <summary>"Y 78%  J 64%" - only when the route offers more than one cabin, otherwise null.</summary>
        public string ClassLoadText { get => _classLoadText; private set => Set(ref _classLoadText, value, nameof(ClassLoadText)); }
        public string ClassLoadTooltip { get => _classLoadTooltip; private set => Set(ref _classLoadTooltip, value, nameof(ClassLoadTooltip)); }

        public string ShareText { get => _shareText; private set => Set(ref _shareText, value, nameof(ShareText)); }

        /// <summary>Balance over the last 30 days (an estimate from monthly figures, see RouteStatistics.EstimateBalanceLast30Days).</summary>
        public double Balance => _balance;
        public string BalanceText { get => _balanceText; private set => Set(ref _balanceText, value, nameof(BalanceText)); }
        public Brush BalanceBrush { get => _balanceBrush; private set => Set(ref _balanceBrush, value, nameof(BalanceBrush)); }

        /// <summary>The balance of each of the last 12 completed months, oldest first.</summary>
        public IReadOnlyList<double> Trend { get => _trend; private set => Set(ref _trend, value, nameof(Trend)); }
        public Brush TrendBrush { get => _trendBrush; private set => Set(ref _trendBrush, value, nameof(TrendBrush)); }

        /// <summary>Profit margin over the last 12 completed months, in percent (a sort option; NaN-free, 0 with no income).</summary>
        public double Margin12 => _margin12;

        public IReadOnlyList<RouteFlag> Flags { get => _flags; private set => Set(ref _flags, value, nameof(Flags)); }
        public Brush EdgeBrush { get => _edgeBrush; private set => Set(ref _edgeBrush, value, nameof(EdgeBrush)); }

        // What the filter chips look at
        public bool NeedsAttention => _flags.Count > 0;
        public bool IsLosingMoney => _roundTrips > 0 && _balance < 0;
        public bool HasNoRoundTrips => _roundTrips == 0;

        /// <summary>Passengers and seats over the same window as <see cref="LoadValue"/>, for the network total.</summary>
        public int RecentPassengers { get; private set; }
        public int RecentSeats { get; private set; }

        // Constructor
        public RouteRowViewModel(Route route)
        {
            Route = route;
        }

        // Public funcs

        /// <summary>One cabin's load over the same window as <see cref="LoadValue"/>; NaN when the cabin had no seats.</summary>
        public double GetClassLoad(CabinClass cabinClass)
        {
            return _classLoads.TryGetValue(cabinClass, out double load) ? load : double.NaN;
        }

        /// <summary>Everything that comes from this route's own statistics - cheap, so it follows every simulated day.</summary>
        public void UpdateLight()
        {
            RouteStatistics stats = Route.RouteStatistics;
            RouteStatisticsPeriod recent = stats.RecentMonths;

            _roundTrips = Route.ScheduledFlights.Count;
            RoundTripsText = _roundTrips.ToString("N0");

            // Load, overall and per cabin the route actually offers
            double load = recent.FillingPercentage;
            bool hasLoad = !double.IsNaN(load) && !double.IsInfinity(load);
            _loadValue = hasLoad ? load : double.NaN;
            LoadText = hasLoad ? $"{load:N0}%" : "-";
            LoadSegments = hasLoad
                ? new List<BarSegment>
                {
                    new BarSegment(Math.Max(0.01, load), LoadBrush(load)),
                    new BarSegment(Math.Max(0.01, 100 - load), ThemeBrushes.Get("ControlBorderBrush"))
                }
                : new List<BarSegment>();

            RecentPassengers = recent.Passengers;
            RecentSeats = recent.AvailableSeats;

            List<CabinClass> offered = CabinClassInfo.AllClasses.Where(c => Route.IsClassEnabled(c)).ToList();
            _classLoads.Clear();
            List<string> shortParts = new List<string>();
            List<string> longParts = new List<string>();

            foreach (CabinClass cabin in offered)
            {
                double cabinLoad = recent.GetFillingPercentage(cabin);
                _classLoads[cabin] = cabinLoad;

                bool has = !double.IsNaN(cabinLoad);
                shortParts.Add($"{CabinClassInfo.Code(cabin)} {(has ? cabinLoad.ToString("N0") + "%" : "-")}");
                longParts.Add($"{CabinClassInfo.Label(cabin)} ({CabinClassInfo.Code(cabin)}): {(has ? cabinLoad.ToString("N0") + "%" : "no seats flown yet")}");
            }

            ClassLoadText = offered.Count > 1 ? string.Join("   ", shortParts) : null;
            ClassLoadTooltip = longParts.Count > 0
                ? "Load over the last month and this month so far\n" + string.Join("\n", longParts)
                : "Load over the last month and this month so far";

            // Money
            _balance = stats.EstimateBalanceLast30Days();
            BalanceText = _roundTrips == 0 && Math.Abs(_balance) < 0.5 ? "-" : MoneyFormatting.Compact(_balance, withSign: true);
            BalanceBrush = ThemeBrushes.Get(_balance >= 0 ? "IncomeBrush" : "ExpenseBrush");

            IReadOnlyList<double> months = stats.GetCompletedMonthlyBalances(12);
            if (!months.SequenceEqual(_trend))
                Trend = months;

            TrendBrush = ThemeBrushes.Get(months.Count > 1 && months[months.Count - 1] < months[0] ? "ExpenseBrush" : "IncomeBrush");
            _margin12 = stats.Last12Months.Margin;

            RebuildFlags();
        }

        /// <summary>
        /// Market share and seats-versus-demand: both need competitors' statistics or the demand table, so
        /// they are updated about weekly. <paramref name="weeklyDemandTotal"/> comes from
        /// RouteMarketAnalysis.GetWeeklyTotalDemand, computed once for all routes.
        /// </summary>
        public void UpdateHeavy(double weeklyDemandTotal)
        {
            double share = Route.GetMarketShare(s => s.RecentMonths);
            ShareText = _roundTrips > 0 ? $"{share:N0}%" : "-";

            _oversupplied = false;

            foreach (CabinClass cabin in CabinClassInfo.AllClasses.Where(c => Route.IsClassEnabled(c)))
            {
                int all = RouteMarketAnalysis.GetWeeklySeats(Route, cabin) + RouteMarketAnalysis.GetCompetitorWeeklySeats(Route, cabin);
                double demand = RouteMarketAnalysis.GetWeeklyBaseDemand(weeklyDemandTotal, cabin);

                if (all > 0 && RouteMarketAnalysis.GetSupplyLevel(all, demand) == SupplyLevel.Oversupplied)
                    _oversupplied = true;
            }

            RebuildFlags();
        }

        // Private funcs

        private void RebuildFlags()
        {
            List<RouteFlag> flags = new List<RouteFlag>();
            bool hasLoad = !double.IsNaN(_loadValue);

            if (_roundTrips == 0)
            {
                flags.Add(new RouteFlag { Text = "No round trips yet", Severity = NoticeSeverity.Warning });
            }
            else
            {
                if (_balance < 0)
                    flags.Add(new RouteFlag { Text = "Losing money", Severity = NoticeSeverity.Critical });

                if (hasLoad && _loadValue < LowLoad)
                    flags.Add(new RouteFlag { Text = "Low load", Severity = NoticeSeverity.Warning });

                if (_oversupplied)
                    flags.Add(new RouteFlag { Text = "Seats above demand", Severity = NoticeSeverity.Warning });
            }

            // Only replace the list when it really changed, so a tag does not flicker every tick.
            if (flags.Count != _flags.Count || flags.Where((f, i) => f.Text != _flags[i].Text).Any())
                Flags = flags;

            EdgeBrush = _roundTrips == 0
                ? ThemeBrushes.Get("WarningBrush")
                : (_balance < 0 ? ThemeBrushes.Get("AccentBrush") : LoadBrush(hasLoad ? _loadValue : GoodLoad));

            OnPropertyChanged(nameof(NeedsAttention));
            OnPropertyChanged(nameof(IsLosingMoney));
            OnPropertyChanged(nameof(HasNoRoundTrips));
            OnPropertyChanged(nameof(RoundTrips));
            OnPropertyChanged(nameof(LoadValue));
            OnPropertyChanged(nameof(Balance));
            OnPropertyChanged(nameof(Margin12));
        }

        private static Brush LoadBrush(double load)
        {
            if (load >= GoodLoad)
                return ThemeBrushes.Get("IncomeBrush");

            return load >= LowLoad ? ThemeBrushes.Get("WarningBrush") : ThemeBrushes.Get("AccentBrush");
        }

        private static string Place(Airport airport)
        {
            return string.IsNullOrWhiteSpace(airport.Town) ? airport.Name : airport.Town;
        }

        private void Set<T>(ref T field, T value, string name)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return;

            field = value;
            OnPropertyChanged(name);
        }
    }
}
