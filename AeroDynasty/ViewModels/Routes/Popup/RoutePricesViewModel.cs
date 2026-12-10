using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// The Adjust Prices popup (replaces EditRoutePopupViewModel). Every cabin the airline has researched
    /// gets its own card (a cabin that is not researched yet is not shown at all). Each card
    /// shows the market rate, the current price and what share of demand the typed price would win.
    /// Nothing changes on the route until Apply.
    ///
    /// What it deliberately does NOT show is estimated load or income at the new price: no side-effect-free
    /// estimator exists (see known_bugs.md, Pending), so only "demand captured" - which has a closed form -
    /// is previewed.
    /// </summary>
    public class RoutePricesViewModel : _BaseViewModel
    {
        // Private vars
        private readonly IRouteService _routeService = new RouteService();
        private readonly Route _route;
        private string _saveProblem;

        // Public vars
        public Route Route => _route;
        public string RouteCodes => _route.Origin.ICAO + " > " + _route.Destination.ICAO;
        public string RouteNames => _route.Origin.Name + " to " + _route.Destination.Name;
        public string DistanceText => $"{_route.Distance:N0} km";

        public IReadOnlyList<CabinPriceRowViewModel> Cabins { get; }

        /// <summary>Seats per week, competitors' seats and demand for each cabin the airline can sell (both directions).</summary>
        public IReadOnlyList<PlannerMarketRow> MarketRows { get; }

        /// <summary>Why Apply was refused; null until it is.</summary>
        public string SaveProblem
        {
            get => _saveProblem;
            private set { _saveProblem = value; OnPropertyChanged(nameof(SaveProblem)); }
        }

        // Commands and events
        public ICommand MatchMarketCommand { get; }
        public ICommand UnderMarketCommand { get; }
        public ICommand OverMarketCommand { get; }
        public ICommand ResetCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }
        public event Action CloseRequest;

        // Constructor
        public RoutePricesViewModel(Route route)
        {
            _route = route;

            double demandTotal = RouteMarketAnalysis.GetWeeklyTotalDemand(route);
            List<CabinPriceRowViewModel> cabins = new List<CabinPriceRowViewModel>();
            List<PlannerMarketRow> market = new List<PlannerMarketRow>();

            IReadOnlyList<CabinMarket> cabinMarket = RouteMarketAnalysis.GetCabinMarket(route, demandTotal);

            foreach (CabinClass cabin in CabinClassInfo.AllClasses)
            {
                CabinMarket figures = cabinMarket.First(m => m.CabinClass == cabin);
                int own = figures.OwnSeats;
                cabins.Add(new CabinPriceRowViewModel(route, cabin, $"{own:N0} seats / week"));

                if (route.Owner.UnlockedCabinClasses.Contains(cabin))
                {
                    market.Add(new PlannerMarketRow
                    {
                        Code = CabinClassInfo.Code(cabin),
                        YourSeats = own.ToString("N0"),
                        CompetitorSeats = figures.CompetitorSeats.ToString("N0"),
                        Demand = figures.Demand.ToString("N0")
                    });
                }
            }

            // Only cabins the airline has researched are listed - a locked cabin has nothing to adjust.
            Cabins = cabins.Where(c => c.IsUnlocked).ToList();
            MarketRows = market;

            MatchMarketCommand = new RelayCommand(() => SetAll(row => row.MarketPrice));
            UnderMarketCommand = new RelayCommand(() => SetAll(row => row.MarketPrice * 0.95));
            OverMarketCommand = new RelayCommand(() => SetAll(row => row.MarketPrice * 1.05));
            ResetCommand = new RelayCommand(() =>
            {
                foreach (CabinPriceRowViewModel row in Cabins)
                    row.Reset();
            });
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(() => CloseRequest?.Invoke());
        }

        // Private funcs

        /// <summary>Quick-set: applies to every cabin that is researched and switched on.</summary>
        private void SetAll(Func<CabinPriceRowViewModel, double> price)
        {
            foreach (CabinPriceRowViewModel row in Cabins.Where(r => r.IsEditable))
                row.Price = price(row);
        }

        // Command handling
        private void Save()
        {
            // Cabins holds only researched cabins (see the constructor).
            OperationResult result = _routeService.SetFares(_route,
                Cabins.Select(row => new CabinFare(row.CabinClass, new Price(row.Price), row.IsEnabled)).ToList());

            if (!result.Success)
            {
                SaveProblem = result.Reason;
                return;
            }

            CloseRequest?.Invoke();
        }
    }
}
