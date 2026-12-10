using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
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
        private static readonly Dictionary<string, Func<UsedAircraftListing, IComparable>> _sortValues =
            new Dictionary<string, Func<UsedAircraftListing, IComparable>>
            {
                { "Name", l => l.Model.Name },
                { "Manufacturer", l => l.Model.Manufacturer.Name },
                { "Type", l => l.Model.Type.ToString() },
                { "Price", l => l.AskingPrice.Amount },
                { "Engine", l => l.Model.EngineType.ToString() },
                { "Built", l => l.ProductionDate },
                // Older = built longer ago, so the date turned round
                { "Age", l => -l.ProductionDate.Ticks },
                { "Km", l => l.KmFlown },
                { "Seats", l => l.Cabin.TotalSeats > 0 ? (IComparable)l.Cabin.TotalSeats : null },
                { "Cargo", l => l.Model.maxCargo > 0 ? (IComparable)l.Model.maxCargo : null },
                { "Range", l => l.Model.maxRange },
                { "Cruise", l => l.Model.CruisingSpeed },
                { "Runway", l => l.Model.minRunwayLength },
                { "TakeoffWeight", l => l.Model.MaximumTakeoffWeight },
                { "Fuel", l => l.Model.FuelConsumptionRate },
                { "FlightCrew", l => l.Model.FlightCrew },
                { "CabinCrew", l => l.Model.CabinCrew },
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
        private List<UsedAircraftListing> _shownListings = new List<UsedAircraftListing>();
        // The families folded shut, so they stay shut when the table is rebuilt
        private readonly HashSet<string> _folded = new HashSet<string>();

        // Public vars

        /// <summary>
        /// The listings that pass the search and the filter, as the table shows them: family headings with
        /// their listings under them (while unfolded) and the listings that have no family mates.
        /// </summary>
        public ObservableCollection<UsedListingRowViewModel> Rows { get; } = new ObservableCollection<UsedListingRowViewModel>();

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
            SortCommand = new RelayCommand(Sort);
            SelectRowCommand = new RelayCommand(SelectRow);
            AddToBasketCommand = new RelayCommand(p =>
            {
                if (p is UsedListingRowViewModel row && !row.IsFamily)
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

            return new[] { row.Name, row.Detail, row.Manufacturer, row.Listing.Model.Family ?? string.Empty }
                .Any(text => text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private void ShowRows()
        {
            BuildFilters();

            List<UsedListingRowViewModel> shown = _allRows
                .Where(r => MatchesFilter(r, FilterKey) && MatchesSearch(r))
                .ToList();

            shown.Sort((a, b) => Compare(a.Listing, b.Listing));

            // Left alone when nothing differs, so the daily change of cash does not reset the scroll position
            List<UsedAircraftListing> listings = shown.Select(r => r.Listing).ToList();
            if (listings.SequenceEqual(_shownListings))
                return;

            _shownListings = listings;
            Rows.Clear();

            // A family with two or more listings gets a heading. GroupBy keeps the sorted order, so a family
            // takes the place of its first listing.
            foreach (var family in shown.GroupBy(r => GetFamily(r.Listing.Model)))
            {
                List<UsedListingRowViewModel> variants = family.ToList();

                foreach (UsedListingRowViewModel row in variants)
                    row.IsVariant = variants.Count > 1;

                if (variants.Count == 1)
                {
                    Rows.Add(variants[0]);
                    continue;
                }

                var heading = new UsedListingRowViewModel(family.Key, variants) { IsExpanded = !_folded.Contains(family.Key) };
                Rows.Add(heading);

                if (!heading.IsExpanded)
                    continue;

                foreach (UsedListingRowViewModel row in variants)
                    Rows.Add(row);
            }
        }

        private static string GetFamily(AircraftModel model) =>
            string.IsNullOrWhiteSpace(model.Family) ? model.Name : model.Family;

        // By type and then price to start with, and to settle ties
        private int Compare(UsedAircraftListing a, UsedAircraftListing b)
        {
            int result = SortedBy == null ? 0 : SortOrder.Compare(_sortValues[SortedBy](a), _sortValues[SortedBy](b), SortDescending);

            if (result == 0)
                result = string.Compare(a.Model.Name, b.Model.Name, StringComparison.CurrentCulture);

            return result != 0 ? result : a.AskingPrice.Amount.CompareTo(b.AskingPrice.Amount);
        }

        // Rows are inserted and removed in place, so the table keeps its scroll position
        private void ToggleFamily(UsedListingRowViewModel heading)
        {
            int index = Rows.IndexOf(heading);

            if (heading.IsExpanded)
            {
                _folded.Add(heading.Name);

                foreach (UsedListingRowViewModel row in heading.Variants)
                    Rows.Remove(row);
            }
            else
            {
                _folded.Remove(heading.Name);

                foreach (UsedListingRowViewModel row in heading.Variants)
                    Rows.Insert(++index, row);
            }

            heading.IsExpanded = !heading.IsExpanded;
        }

        private void AddToBasket(UsedAircraftListing listing)
        {
            // It can have been sold since the button or the details popup was shown
            if (!GameData.Instance.UsedListings.Contains(listing) || GameData.Instance.UserData.Basket.Any(l => l.Listing == listing))
                return;

            GameData.Instance.UserData.Basket.Add(new AircraftOrderLine(listing));
        }

        // Command handling

        // A click on a family heading folds it; on a listing it shows its details, with the way into the basket unless it is there already
        private void SelectRow(object parameter)
        {
            if (!(parameter is UsedListingRowViewModel row))
                return;

            if (row.IsFamily)
            {
                ToggleFamily(row);
                return;
            }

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
