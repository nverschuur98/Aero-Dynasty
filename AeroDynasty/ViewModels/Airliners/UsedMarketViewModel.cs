using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Airliners.Popup;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Form;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>
    /// The used airliner market. The market, the basket and the cash all change while the page is open (the
    /// game keeps running), so it listens to all three - weakly, as they outlive the page.
    /// </summary>
    public class UsedMarketViewModel : _BaseViewModel
    {
        private const string AllFilter = "all";
        private const string PassengerFilter = "passenger";
        private const string CargoFilter = "cargo";
        private const string AffordableFilter = "affordable";

        // What each sortable column sorts on, by the column's sort key. Null goes last either way.
        private static readonly Dictionary<string, Func<UsedListingRowViewModel, IComparable>> _sortValues =
            new Dictionary<string, Func<UsedListingRowViewModel, IComparable>>
            {
                { "Name", r => r.ModelName },
                { "Type", r => r.TypeText },
                { "Economy", r => Seats(r, CabinClass.Economy) },
                { "PremiumEconomy", r => Seats(r, CabinClass.PremiumEconomy) },
                { "Business", r => Seats(r, CabinClass.Business) },
                { "First", r => Seats(r, CabinClass.First) },
                { "Cargo", r => r.Cargo > 0 ? (IComparable)r.Cargo : null },
                { "Range", r => r.Listing.Model.maxRange },
                { "Built", r => r.Listing.ProductionDate },
                // Older = built longer ago, so the date turned round
                { "Age", r => -r.Listing.ProductionDate.Ticks },
                { "Km", r => r.Listing.KmFlown },
                { "Surcharge", r => r.IsSurcharged ? (IComparable)r.Surcharge : null },
                { "Price", r => r.Listing.AskingPrice.Amount },
            };

        // Private vars
        private readonly IUsedMarketService _market = new UsedMarketService();
        private readonly Airline _player = GameData.Instance.UserData.Airline;
        private List<UsedListingRowViewModel> _allRows = new List<UsedListingRowViewModel>();
        private IReadOnlyList<FilterOption> _filters;
        private string _searchText;
        private string _filterKey = AllFilter;
        private string _sortedBy;
        private bool _sortDescending;

        // Public vars

        /// <summary>The listings that pass the search and the filter, in the shown order.</summary>
        public ObservableCollection<UsedListingRowViewModel> Rows { get; } = new ObservableCollection<UsedListingRowViewModel>();

        /// <summary>Seat columns of cabin classes the player has not unlocked, as in the fleet table.</summary>
        public IReadOnlyList<string> HiddenSeatColumns { get; }

        public IReadOnlyList<FilterOption> Filters
        {
            get => _filters;
            private set { _filters = value; OnPropertyChanged(nameof(Filters)); }
        }

        public string SearchText
        {
            get => _searchText;
            set { _searchText = value; OnPropertyChanged(nameof(SearchText)); ShowRows(); }
        }

        public string FilterKey
        {
            get => _filterKey;
            set { _filterKey = value; OnPropertyChanged(nameof(FilterKey)); ShowRows(); }
        }

        /// <summary>The sort key of the sorted column; null while the table is in its starting order.</summary>
        public string SortedBy
        {
            get => _sortedBy;
            private set { _sortedBy = value; OnPropertyChanged(nameof(SortedBy)); }
        }

        public bool SortDescending
        {
            get => _sortDescending;
            private set { _sortDescending = value; OnPropertyChanged(nameof(SortDescending)); }
        }

        // Commands
        public ICommand SortCommand { get; }
        public ICommand AddToBasketCommand { get; }
        public ICommand SelectRowCommand { get; }

        // Constructor
        public UsedMarketViewModel()
        {
            HiddenSeatColumns = Enum.GetValues(typeof(CabinClass))
                .Cast<CabinClass>()
                .Where(c => !_player.UnlockedCabinClasses.Contains(c))
                .Select(c => c.ToString())
                .ToList();

            SortCommand = new RelayCommand(Sort);
            SelectRowCommand = new RelayCommand(SelectRow);
            AddToBasketCommand = new RelayCommand(p =>
            {
                if (p is UsedListingRowViewModel row)
                    AddToBasket(row.Listing);
            });

            CollectionChangedEventManager.AddHandler(GameData.Instance.UsedListings, OnMarketChanged);
            CollectionChangedEventManager.AddHandler(GameData.Instance.UserData.Basket, OnBasketChanged);
            PropertyChangedEventManager.AddHandler(_player, OnCashChanged, nameof(Airline.CashBalance));

            LoadRows();
        }

        // Private funcs

        // Rows that are still listed are kept, so a month's turnover only builds the new ones
        private void LoadRows()
        {
            Dictionary<UsedAircraftListing, UsedListingRowViewModel> existing = _allRows.ToDictionary(r => r.Listing);

            _allRows = _market.GetListings()
                .Select(l => existing.TryGetValue(l, out UsedListingRowViewModel row) ? row : new UsedListingRowViewModel(l))
                .ToList();

            MarkBasket();
            ShowRows();
        }

        private void MarkBasket()
        {
            foreach (UsedListingRowViewModel row in _allRows)
                row.IsInBasket = GameData.Instance.UserData.Basket.Any(l => l.Listing == row.Listing);
        }

        private void BuildFilters()
        {
            FilterOption Option(string key, string label) =>
                new FilterOption(key, $"{label} {_allRows.Count(r => MatchesFilter(r, key))}");

            Filters = new[]
            {
                Option(AllFilter, "All"),
                Option(PassengerFilter, "Passenger"),
                Option(CargoFilter, "Cargo"),
                Option(AffordableFilter, "Affordable")
            };
        }

        // A mixed aircraft is both a passenger and a cargo one
        private bool MatchesFilter(UsedListingRowViewModel row, string key)
        {
            switch (key)
            {
                case PassengerFilter: return row.Listing.Model.Type != AircraftType.Cargo;
                case CargoFilter: return row.Listing.Model.Type != AircraftType.Passenger;
                case AffordableFilter: return _player.SufficientCash(row.Listing.AskingPrice);
                default: return true;
            }
        }

        private bool MatchesSearch(UsedListingRowViewModel row)
        {
            if (string.IsNullOrWhiteSpace(SearchText))
                return true;

            string search = SearchText.Trim();

            return new[] { row.ModelName, row.Registration, row.Listing.Model.Manufacturer.Name }
                .Any(text => text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private void ShowRows()
        {
            BuildFilters();

            List<UsedListingRowViewModel> shown = _allRows
                .Where(r => MatchesFilter(r, FilterKey) && MatchesSearch(r))
                .ToList();

            shown.Sort(CompareRows);

            // Left alone when nothing differs, so the daily change of cash does not reset the scroll position
            if (shown.SequenceEqual(Rows))
                return;

            Rows.Clear();

            foreach (UsedListingRowViewModel row in shown)
                Rows.Add(row);
        }

        // By model and then price to start with, and to settle ties
        private int CompareRows(UsedListingRowViewModel a, UsedListingRowViewModel b)
        {
            int result = SortedBy == null ? 0 : SortOrder.Compare(_sortValues[SortedBy](a), _sortValues[SortedBy](b), SortDescending);

            if (result == 0)
                result = string.Compare(a.ModelName, b.ModelName, StringComparison.CurrentCulture);

            return result != 0 ? result : a.Listing.AskingPrice.Amount.CompareTo(b.Listing.AskingPrice.Amount);
        }

        private static IComparable Seats(UsedListingRowViewModel row, CabinClass cabinClass)
        {
            int seats = row.Listing.Cabin.GetSeats(cabinClass);
            return seats > 0 ? (IComparable)seats : null;
        }

        private void AddToBasket(UsedAircraftListing listing)
        {
            // It can have been sold since the button or the details popup was shown
            if (!GameData.Instance.UsedListings.Contains(listing) || GameData.Instance.UserData.Basket.Any(l => l.Listing == listing))
                return;

            GameData.Instance.UserData.Basket.Add(new Core.Models.AircraftModels.AircraftOrderLine(listing));
        }

        // Command handling

        // A click on a row shows its details, with the way into the basket unless it is there already
        private void SelectRow(object parameter)
        {
            if (!(parameter is UsedListingRowViewModel row))
                return;

            UsedAircraftListing listing = row.Listing;
            AircraftDetails details = AircraftDetails.ForListing(listing);

            if (row.IsInBasket)
                AircraftDetailsViewModel.Show(details);
            else
                AircraftDetailsViewModel.Show(details, "Add to basket", () => AddToBasket(listing));
        }

        // A second click on the same heading turns the order round
        private void Sort(object parameter)
        {
            if (!(parameter is string key) || !_sortValues.ContainsKey(key))
                return;

            SortDescending = SortedBy == key && !SortDescending;
            SortedBy = key;
            ShowRows();
        }

        // Event handling
        private void OnMarketChanged(object sender, NotifyCollectionChangedEventArgs e) => LoadRows();

        private void OnBasketChanged(object sender, NotifyCollectionChangedEventArgs e) => MarkBasket();

        private void OnCashChanged(object sender, PropertyChangedEventArgs e) => ShowRows();
    }
}
