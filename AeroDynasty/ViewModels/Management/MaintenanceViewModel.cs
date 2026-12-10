using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// Management &gt; Maintenance: what each of the player's airliners costs to maintain, and why. Read
    /// only, and a snapshot of the day the page was opened (like the Fleet page).
    /// </summary>
    public class MaintenanceViewModel : _BaseViewModel
    {
        private enum Filter { All, Surcharged, NotAssigned }

        private readonly IFleetService _fleetService = new FleetService();
        private readonly IRouteService _routeService = new RouteService();

        private readonly List<MaintenanceRowViewModel> _allRows;
        private Filter _filter = Filter.All;

        /// <summary>The rows the selected filter lets through.</summary>
        public IReadOnlyList<MaintenanceRowViewModel> Rows { get; private set; }

        public string AllLabel { get; }
        public string SurchargedLabel { get; }
        public string NotAssignedLabel { get; }

        public bool IsAllSelected => _filter == Filter.All;
        public bool IsSurchargedSelected => _filter == Filter.Surcharged;
        public bool IsNotAssignedSelected => _filter == Filter.NotAssigned;

        public ICommand ShowAllCommand { get; }
        public ICommand ShowSurchargedCommand { get; }
        public ICommand ShowNotAssignedCommand { get; }

        // Summary cards
        public string LastMonthText { get; }
        public string AverageAgeText { get; }
        public string NotAssignedText { get; }

        public MaintenanceViewModel()
        {
            ShowAllCommand = new RelayCommand(() => SetFilter(Filter.All));
            ShowSurchargedCommand = new RelayCommand(() => SetFilter(Filter.Surcharged));
            ShowNotAssignedCommand = new RelayCommand(() => SetFilter(Filter.NotAssigned));

            Airline player = GameData.Instance.UserData.Airline;
            IReadOnlyList<Airliner> fleet = _fleetService.GetFleet(player);

            HashSet<Airliner> assigned = new HashSet<Airliner>(GameData.Instance.Routes
                .SelectMany(r => r.ScheduledFlights)
                .Select(s => s.AssignedAirliner));

            _allRows = fleet
                .Select(a => new MaintenanceRowViewModel(a, _fleetService.GetMaintenance(a), assigned.Contains(a)))
                .OrderBy(r => r.Registration)
                .ToList();

            int notAssigned = _allRows.Count(r => !r.IsAssigned);

            AllLabel = $"All {_allRows.Count}";
            SurchargedLabel = $"Surcharged {_allRows.Count(r => r.IsSurcharged)}";
            NotAssignedLabel = $"Not assigned {notAssigned}";
            NotAssignedText = notAssigned.ToString(CultureInfo.CurrentCulture);

            // Statistics store costs as negative amounts; the card shows what was spent
            RouteStatisticsPeriod lastMonth = _routeService.GetNetworkStatistics(player).GetPreviousMonth();
            Price spent = (lastMonth?.GetCost(CostCategory.Maintenance) ?? new Price(0)) * -1;
            LastMonthText = Currency.Default.FormatWhole(spent.Amount);

            DateTime today = GameState.Instance.CurrentDate;
            AverageAgeText = fleet.Count == 0
                ? "–"
                : fleet.Average(a => (today - a.ProductionDate).TotalDays / 365.25).ToString("0.0", CultureInfo.CurrentCulture) + " years";

            Rows = _allRows;
        }

        private void SetFilter(Filter filter)
        {
            _filter = filter;

            Rows = _allRows
                .Where(r => filter == Filter.All
                    || (filter == Filter.Surcharged && r.IsSurcharged)
                    || (filter == Filter.NotAssigned && !r.IsAssigned))
                .ToList();

            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(IsAllSelected));
            OnPropertyChanged(nameof(IsSurchargedSelected));
            OnPropertyChanged(nameof(IsNotAssignedSelected));
        }
    }
}
