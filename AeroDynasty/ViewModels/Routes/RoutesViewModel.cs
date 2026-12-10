using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Form;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// The routes overview: a summary of the whole network, a map, and one row per route (see
    /// <see cref="RouteRowViewModel"/>) that can be filtered (needs attention, losing money, no round
    /// trips), searched and sorted - including by filling percentage overall or per cabin.
    ///
    /// Rows are persistent objects updated in place and the list is re-ordered by moving rows, never by
    /// replacing them, so a click is never lost to a row that was swapped out under the mouse (the same
    /// trap the route page's chart legends fell into). The cheap, own-statistics figures follow every
    /// simulated day; market share and the seats-versus-demand warning are rebuilt about weekly.
    /// </summary>
    public class RoutesViewModel : _BaseViewModel
    {
        public enum RouteFilter
        {
            All,
            NeedsAttention,
            LosingMoney,
            NoRoundTrips
        }

        // Private vars
        private const int _heavyEveryTicks = 7;

        private readonly Dictionary<Route, RouteRowViewModel> _rowsByRoute = new Dictionary<Route, RouteRowViewModel>();
        private readonly List<RouteRowViewModel> _allRows = new List<RouteRowViewModel>();
        private int _tick;
        private string _searchString;
        private RouteFilter _filter = RouteFilter.All;
        private RouteSortOption _selectedSort;
        private bool _sortDescending;

        private string _routesText, _routesCaption, _roundTripsText, _roundTripsCaption;
        private string _networkLoadText, _balanceText;
        private double _networkLoadProgress = double.NaN;
        private Brush _balanceBrush;
        private IReadOnlyList<FilterOption> _filters;

        // Public vars

        /// <summary>Every route of the user's airline, for the map (not filtered: the map is the whole network).</summary>
        public ICollectionView Routes { get; }

        /// <summary>The rows currently shown, after the filter, search and sort.</summary>
        public ObservableCollection<RouteRowViewModel> Rows { get; } = new ObservableCollection<RouteRowViewModel>();

        public IReadOnlyList<RouteSortOption> SortOptions { get; }

        public RouteSortOption SelectedSort
        {
            get => _selectedSort;
            set
            {
                if (value == null || value == _selectedSort)
                    return;

                _selectedSort = value;
                _sortDescending = value.DescendingFirst;
                OnPropertyChanged(nameof(SelectedSort));
                OnPropertyChanged(nameof(SortedBy));
                OnPropertyChanged(nameof(SortDescending));
                Rebuild();
            }
        }

        /// <summary>The column heading to mark; null when sorted on something no column shows.</summary>
        public string SortedBy => _selectedSort.Key;
        public bool SortDescending => _sortDescending;

        public string SearchString
        {
            get => _searchString;
            set
            {
                _searchString = value;
                OnPropertyChanged(nameof(SearchString));
                Rebuild();
            }
        }

        // Filter buttons beside the search field. Their counts change while the game runs.
        public IReadOnlyList<FilterOption> Filters { get => _filters; private set { _filters = value; OnPropertyChanged(nameof(Filters)); } }

        /// <summary>The pressed filter button, as the <see cref="RouteFilter"/> name.</summary>
        public string SelectedFilterKey
        {
            get => _filter.ToString();
            set
            {
                if (!Enum.TryParse(value, out RouteFilter filter) || filter == _filter)
                    return;

                _filter = filter;
                OnPropertyChanged(nameof(SelectedFilterKey));
                Rebuild();
            }
        }

        // Summary strip
        public string RoutesText { get => _routesText; private set { _routesText = value; OnPropertyChanged(nameof(RoutesText)); } }
        public string RoutesCaption { get => _routesCaption; private set { _routesCaption = value; OnPropertyChanged(nameof(RoutesCaption)); } }
        public string RoundTripsText { get => _roundTripsText; private set { _roundTripsText = value; OnPropertyChanged(nameof(RoundTripsText)); } }
        public string RoundTripsCaption { get => _roundTripsCaption; private set { _roundTripsCaption = value; OnPropertyChanged(nameof(RoundTripsCaption)); } }
        public string NetworkLoadText { get => _networkLoadText; private set { _networkLoadText = value; OnPropertyChanged(nameof(NetworkLoadText)); } }
        public double NetworkLoadProgress { get => _networkLoadProgress; private set { _networkLoadProgress = value; OnPropertyChanged(nameof(NetworkLoadProgress)); } }
        public string BalanceText { get => _balanceText; private set { _balanceText = value; OnPropertyChanged(nameof(BalanceText)); } }
        public Brush BalanceBrush { get => _balanceBrush; private set { _balanceBrush = value; OnPropertyChanged(nameof(BalanceBrush)); } }

        public bool HasRows => Rows.Count > 0;
        public bool HasNoRoutes => _allRows.Count == 0;

        // Commands and events
        public ICommand OpenRouteCommand { get; }
        public ICommand OpenAirportCommand { get; }
        public ICommand CreateRouteCommand { get; }
        public ICommand SortCommand { get; }
        public event Action<Route> RouteOpenRequest;
        public event Action<Airport> AirportOpenRequest;
        public event Action NewRouteRequest;

        // Constructor
        public RoutesViewModel()
        {
            Routes = CollectionViewSource.GetDefaultView(UserRoutes().ToList());

            SortOptions = BuildSortOptions();
            _selectedSort = SortOptions[0];
            _sortDescending = _selectedSort.DescendingFirst;

            OpenRouteCommand = new RelayCommand(OpenRoute);
            OpenAirportCommand = new RelayCommand(OpenAirport);
            CreateRouteCommand = new RelayCommand(() => NewRouteRequest?.Invoke());
            SortCommand = new RelayCommand(Sort);

            UpdateAll(heavy: true);
        }

        // Private funcs

        private static IEnumerable<Route> UserRoutes()
        {
            return GameData.Instance.Routes.Where(r => r.Owner == GameData.Instance.UserData.Airline);
        }

        private List<RouteSortOption> BuildSortOptions()
        {
            List<RouteSortOption> options = new List<RouteSortOption>
            {
                new RouteSortOption("Balance, last 30 days", "Balance", r => r.Balance),
                new RouteSortOption("Load, all cabins", "Load", r => Figure(r.LoadValue))
            };

            // One load option per cabin the airline can sell - the split of the filling percentage over the classes.
            foreach (var cabin in CabinClassInfo.AllClasses.Where(c => GameData.Instance.UserData.Airline.UnlockedCabinClasses.Contains(c)))
            {
                var captured = cabin;
                options.Add(new RouteSortOption($"Load, {CabinClassInfo.Label(captured)}", null,
                    r => Figure(r.GetClassLoad(captured))));
            }

            options.Add(new RouteSortOption("Profit margin, last 12 months", "Margin", r => Figure(r.Margin12)));
            options.Add(new RouteSortOption("Market share", "Share", r => Figure(r.ShareValue)));
            options.Add(new RouteSortOption("Round trips", "RoundTrips", r => r.RoundTrips));
            options.Add(new RouteSortOption("Distance", "Distance", r => r.Route.Distance));
            options.Add(new RouteSortOption("Name", "Name", r => r.Code, descendingFirst: false));

            return options;
        }

        // "No data" is NaN on a row and null to the sort
        private static IComparable Figure(double value) => double.IsNaN(value) ? null : (IComparable)value;

        /// <summary>
        /// Brings every row up to date (light always, heavy on the weekly beat or for a route seen for
        /// the first time), refreshes the summary strip, then re-applies filter and sort.
        /// </summary>
        private void UpdateAll(bool heavy)
        {
            List<Route> current = UserRoutes().ToList();

            // Rows for routes that appeared, drop rows for routes that are gone.
            List<RouteRowViewModel> fresh = new List<RouteRowViewModel>();
            foreach (Route route in current)
            {
                if (!_rowsByRoute.ContainsKey(route))
                {
                    RouteRowViewModel row = new RouteRowViewModel(route);
                    _rowsByRoute[route] = row;
                    _allRows.Add(row);
                    fresh.Add(row);
                }
            }

            foreach (RouteRowViewModel gone in _allRows.Where(r => !current.Contains(r.Route)).ToList())
            {
                _allRows.Remove(gone);
                _rowsByRoute.Remove(gone.Route);
            }

            Dictionary<Route, double> demand = heavy || fresh.Count > 0
                ? RouteMarketAnalysis.GetWeeklyTotalDemand(current)
                : null;

            foreach (RouteRowViewModel row in _allRows)
            {
                row.UpdateLight();

                if (demand != null && (heavy || fresh.Contains(row)))
                    row.UpdateHeavy(demand.TryGetValue(row.Route, out double total) ? total : 0);
            }

            UpdateSummary();
            Rebuild();
        }

        private void UpdateSummary()
        {
            int attention = _allRows.Count(r => r.NeedsAttention);
            int roundTrips = _allRows.Sum(r => r.RoundTrips);
            int seats = _allRows.Sum(r => CabinClassInfo.AllClasses.Sum(c => RouteMarketAnalysis.GetWeeklySeats(r.Route, c)));
            int passengers = _allRows.Sum(r => r.RecentPassengers);
            int recentSeats = _allRows.Sum(r => r.RecentSeats);
            double balance = _allRows.Sum(r => r.Balance);

            RoutesText = _allRows.Count.ToString("N0");
            RoutesCaption = attention == 0 ? "no route needs attention" : attention == 1 ? "1 needs your attention" : $"{attention} need your attention";

            RoundTripsText = roundTrips.ToString("N0");
            RoundTripsCaption = $"{roundTrips * 2:N0} flights, {seats:N0} seats a week";

            bool hasLoad = recentSeats > 0;
            NetworkLoadText = hasLoad ? $"{passengers * 100.0 / recentSeats:N0}%" : "-";
            NetworkLoadProgress = hasLoad ? passengers * 100.0 / recentSeats : double.NaN;

            BalanceText = MoneyFormatting.Compact(balance, withSign: true);
            BalanceBrush = ThemeBrushes.Get(balance >= 0 ? "IncomeBrush" : "ExpenseBrush");

            Filters = new List<FilterOption>
            {
                new FilterOption(RouteFilter.All.ToString(), $"All {_allRows.Count}"),
                new FilterOption(RouteFilter.NeedsAttention.ToString(), $"Needs attention {attention}"),
                new FilterOption(RouteFilter.LosingMoney.ToString(), $"Losing money {_allRows.Count(r => r.IsLosingMoney)}"),
                new FilterOption(RouteFilter.NoRoundTrips.ToString(), $"No round trips {_allRows.Count(r => r.HasNoRoundTrips)}")
            };

            OnPropertyChanged(nameof(HasNoRoutes));
        }

        private bool PassesFilter(RouteRowViewModel row)
        {
            switch (_filter)
            {
                case RouteFilter.NeedsAttention: return row.NeedsAttention;
                case RouteFilter.LosingMoney: return row.IsLosingMoney;
                case RouteFilter.NoRoundTrips: return row.HasNoRoundTrips;
                default: return true;
            }
        }

        private bool PassesSearch(RouteRowViewModel row)
        {
            if (string.IsNullOrWhiteSpace(_searchString))
                return true;

            Route route = row.Route;
            return Contains(route.Origin?.Name) || Contains(route.Origin?.ICAO) || Contains(route.Origin?.Town)
                || Contains(route.Destination?.Name) || Contains(route.Destination?.ICAO) || Contains(route.Destination?.Town)
                || Contains(route.Name);
        }

        private bool Contains(string text)
        {
            return text != null && text.IndexOf(_searchString, StringComparison.InvariantCultureIgnoreCase) >= 0;
        }

        /// <summary>Applies filter, search and sort, then makes <see cref="Rows"/> match by moving/adding/removing - never replacing.</summary>
        private void Rebuild()
        {
            Comparison<RouteRowViewModel> compare = (a, b) =>
                SortOrder.Compare(_selectedSort.Value(a), _selectedSort.Value(b), _sortDescending);

            List<RouteRowViewModel> wanted = _allRows
                .Where(r => PassesFilter(r) && PassesSearch(r))
                .OrderBy(r => r, Comparer<RouteRowViewModel>.Create(compare))
                .ThenBy(r => r.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < wanted.Count; i++)
            {
                if (i < Rows.Count && Rows[i] == wanted[i])
                    continue;

                int existing = Rows.IndexOf(wanted[i]);

                if (existing >= 0)
                    Rows.Move(existing, i);
                else
                    Rows.Insert(i, wanted[i]);
            }

            while (Rows.Count > wanted.Count)
                Rows.RemoveAt(Rows.Count - 1);

            OnPropertyChanged(nameof(HasRows));
        }

        // Public funcs

        /// <summary>
        /// Called by RoutesView's code-behind on every GameState tick while this page is on screen.
        /// Light figures follow every tick; market share and seats-versus-demand every
        /// <c>_heavyEveryTicks</c>-th one.
        /// </summary>
        public void Refresh()
        {
            _tick++;
            UpdateAll(heavy: _tick % _heavyEveryTicks == 0);
        }

        // Command and event handling
        // A heading picks the matching "Sort by" entry; a second click turns the order round
        private void Sort(object parameter)
        {
            RouteSortOption option = SortOptions.FirstOrDefault(o => o.Key != null && o.Key == parameter as string);

            if (option == null)
                return;

            if (option != _selectedSort)
            {
                SelectedSort = option;
                return;
            }

            _sortDescending = !_sortDescending;
            OnPropertyChanged(nameof(SortDescending));
            Rebuild();
        }

        private void OpenRoute(object parameter)
        {
            Route route = parameter as Route ?? (parameter as RouteRowViewModel)?.Route;

            if (route != null)
            {
                //Raise the event that a route must be opened
                RouteOpenRequest?.Invoke(route);
            }
        }

        private void OpenAirport(object parameter)
        {
            if (parameter is Airport selectedAirport)
            {
                //Raise the event that an airport must be opened
                AirportOpenRequest?.Invoke(selectedAirport);
            }
        }
    }
}
