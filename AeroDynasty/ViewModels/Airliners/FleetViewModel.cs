using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Airliners.Popup;
using AeroDynasty.WPF.Views.Form;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>One paid aircraft that has not arrived, in the "On order" table.</summary>
    public class OnOrderRowViewModel
    {
        public string ModelName { get; }
        public string CabinText { get; }
        public string OrderedText { get; }
        public string DeliveryText { get; }

        public OnOrderRowViewModel(AircraftOnOrder order)
        {
            ModelName = order.Model.Name;
            CabinText = order.Cabin.TotalSeats > 0 ? CabinPresentation.ClassCounts(order.Cabin) : "–";
            OrderedText = order.OrderedOn.ToString("dd-MMM-yyyy");
            DeliveryText = order.DeliveryDate.ToString("dd-MMM-yyyy");
        }
    }

    public class FleetViewModel : _BaseViewModel
    {
        // Private vars
        private const string AllFilter = "all";
        private const string PassengerFilter = "passenger";
        private const string CargoFilter = "cargo";

        private string _searchText;
        private string _filterKey = AllFilter;
        private IReadOnlyList<FilterOption> _filters;
        private readonly Airline _player = GameData.Instance.UserData.Airline;
        private ICollectionView _fleet;
        private IReadOnlyList<OnOrderRowViewModel> _onOrder;

        // Public vars
        public ICollectionView Fleet
        {
            get => _fleet;
            set
            {
                _fleet = value;
                OnPropertyChanged(nameof(Fleet));
            }
        }

        /// <summary>
        /// Seat columns to leave out: a cabin class gets its column only once the player has unlocked it.
        /// The keys match the RecordColumn keys in FleetView.xaml (the CabinClass names).
        /// </summary>
        public IReadOnlyList<string> HiddenSeatColumns { get; }

        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value;
                OnPropertyChanged(nameof(SearchText));
                Fleet.Refresh();
            }
        }

        public string FilterKey
        {
            get => _filterKey;
            set
            {
                // The filter bar can hand over nothing while its options are being replaced
                if (value == null)
                    return;

                _filterKey = value;
                OnPropertyChanged(nameof(FilterKey));
                Fleet.Refresh();
            }
        }

        /// <summary>All, passenger and cargo, each with how many of the fleet it holds.</summary>
        public IReadOnlyList<FilterOption> Filters
        {
            get => _filters;
            private set
            {
                _filters = value;
                OnPropertyChanged(nameof(Filters));
                OnPropertyChanged(nameof(FilterKey));
            }
        }

        /// <summary>The next delivery first.</summary>
        public IReadOnlyList<OnOrderRowViewModel> OnOrder
        {
            get => _onOrder;
            private set
            {
                _onOrder = value;
                OnPropertyChanged(nameof(OnOrder));
                OnPropertyChanged(nameof(HasOrders));
            }
        }

        public bool HasOrders => OnOrder.Count > 0;

        // Commands
        public ICommand SelectRowCommand { get; }

        // Constructor
        public FleetViewModel()
        {
            HiddenSeatColumns = Enum.GetValues(typeof(CabinClass))
                .Cast<CabinClass>()
                .Where(c => !_player.UnlockedCabinClasses.Contains(c))
                .Select(c => c.ToString())
                .ToList();

            SelectRowCommand = new RelayCommand(p =>
            {
                if (p is FleetRowViewModel row)
                    AircraftDetailsViewModel.Show(AircraftDetails.ForAirliner(row.Airliner));
            });

            Load();

            // An aircraft can be delivered or bought while the page is open. A weak subscription, because
            // the list outlives every page.
            CollectionChangedEventManager.AddHandler(GameData.Instance.Airliners, OnAirlinersChanged);
        }

        // Private funcs
        private void Load()
        {
            // Get the fleet from gamedata, as table rows
            List<FleetRowViewModel> rows = GameData.Instance.Airliners
                .Where(a => a.Owner == _player)
                .Select(a => new FleetRowViewModel(a))
                .OrderBy(r => r.Registration)
                .ToList();

            FilterOption Option(string key, string label) =>
                new FilterOption(key, $"{label} {rows.Count(r => MatchesFilter(r, key))}");

            ICollectionView view = CollectionViewSource.GetDefaultView(rows);
            view.Filter = item => Matches((FleetRowViewModel)item);
            Fleet = view;

            Filters = new[] { Option(AllFilter, "All"), Option(PassengerFilter, "Passenger"), Option(CargoFilter, "Cargo") };

            OnOrder = _player.OnOrder
                .OrderBy(o => o.DeliveryDate)
                .Select(o => new OnOrderRowViewModel(o))
                .ToList();
        }

        // A mixed type counts as both, as on the manufacturer pages
        private static bool MatchesFilter(FleetRowViewModel row, string key)
        {
            switch (key)
            {
                case PassengerFilter: return row.Airliner.Model.Type != AircraftType.Cargo;
                case CargoFilter: return row.Airliner.Model.Type != AircraftType.Passenger;
                default: return true;
            }
        }

        // The chosen filter, and the search against registration and type
        private bool Matches(FleetRowViewModel row)
        {
            if (!MatchesFilter(row, FilterKey))
                return false;

            if (string.IsNullOrWhiteSpace(SearchText))
                return true;

            string search = SearchText.Trim();

            return row.Registration.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0
                || row.ModelName.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void OnAirlinersChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            Load();
        }

        // Public funcs

        // Command handling

    }
}
