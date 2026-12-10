using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Form;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Airports
{
    public class AirportsViewModel : _BaseViewModel
    {
        private const string FilterAll = "All";
        private const string FilterDomestic = "Domestic";

        // Private vars
        private ListCollectionView _airports;
        private string _sortedBy = "Name";
        private bool _sortDescending;
        private string _searchString;
        private string _selectedFilter = FilterAll;
        private readonly HashSet<Airport> _domestic;

        // What each sortable column sorts on, by the column's sort key. Null (no IATA code, say) goes last.
        private static readonly Dictionary<string, Func<Airport, string>> _sortValues =
            new Dictionary<string, Func<Airport, string>>
            {
                { "Name", a => a.Name },
                { "IATA", a => a.IATA },
                { "ICAO", a => a.ICAO },
                { "Country", a => a.Country?.Name },
            };

        // Public vars
        public ICollectionView Airports => _airports;

        /// <summary>The sort key of the column the list is sorted by.</summary>
        public string SortedBy
        {
            get => _sortedBy;
            private set
            {
                _sortedBy = value;
                OnPropertyChanged(nameof(SortedBy));
            }
        }

        public bool SortDescending
        {
            get => _sortDescending;
            private set
            {
                _sortDescending = value;
                OnPropertyChanged(nameof(SortDescending));
            }
        }

        public string SearchString
        {
            get => _searchString;
            set
            {
                _searchString = value;
                OnPropertyChanged(nameof(SearchString));
                Airports.Refresh();
            }
        }

        /// <summary>The All / Domestic buttons beside the search field, each with its count.</summary>
        public IReadOnlyList<FilterOption> Filters { get; }

        public string SelectedFilter
        {
            get => _selectedFilter;
            set
            {
                _selectedFilter = value;
                OnPropertyChanged(nameof(SelectedFilter));
                Airports.Refresh();
            }
        }

        // Commands and events
        public ICommand OpenAirportCommand { get; }
        public ICommand SortCommand { get; }
        public event Action<Airport> OpenAirportRequest;

        // Constructor
        public AirportsViewModel()
        {
            //Get all airports
            // A ListCollectionView of its own, for CustomSort
            _airports = new ListCollectionView(Airport.GetAirports().Cast<Airport>().ToList());

            // Which of them are domestic, worked out once.
            // Same-nation test rather than Country identity: an airline's Country is one entry (Lufthansa =
            // Germany) while the area timeline can move its home areas onto other entries (West/East
            // Germany 1949-1990) - see known_bugs #42.
            List<Airport> all = Airports.Cast<Airport>().ToList();
            _domestic = new HashSet<Airport>(all.Where(a => AeroDynasty.Core.Models.Core.AreaChangeManager.IsSameNation(a.Country, GameData.Instance.UserData.Airline.Country)));

            Filters = new List<FilterOption>
            {
                new FilterOption(FilterAll, $"All · {all.Count:N0}"),
                new FilterOption(FilterDomestic, $"Domestic · {_domestic.Count:N0}")
            };

            Airports.Filter = FilterAirports;

            // By name to start with
            ApplySort();

            // Bind commands
            OpenAirportCommand = new RelayCommand(OpenAirport);
            SortCommand = new RelayCommand(Sort);
        }

        // Private funcs
        private bool FilterAirports(object item)
        {
            if (!(item is Airport airport))
            {
                return false;
            }

            if (_selectedFilter == FilterDomestic && !_domestic.Contains(airport))
            {
                return false;
            }

            if (string.IsNullOrEmpty(SearchString))
            {
                return true;
            }

            return airport.Name?.IndexOf(SearchString, StringComparison.InvariantCultureIgnoreCase) >= 0 ||
                   airport.IATA?.IndexOf(SearchString, StringComparison.InvariantCultureIgnoreCase) >= 0 ||
                   airport.ICAO?.IndexOf(SearchString, StringComparison.InvariantCultureIgnoreCase) >= 0 ||
                   airport.Country?.Name?.IndexOf(SearchString, StringComparison.InvariantCultureIgnoreCase) >= 0;
        }

        private void ApplySort()
        {
            _airports.CustomSort = Comparer<object>.Create((a, b) => CompareAirports((Airport)a, (Airport)b));
        }

        private int CompareAirports(Airport a, Airport b)
        {
            Func<Airport, string> value = _sortValues[SortedBy];

            // An empty code counts as missing
            string valueA = value(a);
            string valueB = value(b);
            int result = SortOrder.Compare(string.IsNullOrEmpty(valueA) ? null : valueA,
                string.IsNullOrEmpty(valueB) ? null : valueB, SortDescending);

            return result != 0 ? result : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
        }

        // Public funcs

        // Command handling
        // A second click on the same heading turns the order round
        private void Sort(object parameter)
        {
            if (!(parameter is string key) || !_sortValues.ContainsKey(key))
                return;

            SortDescending = SortedBy == key && !SortDescending;
            SortedBy = key;
            ApplySort();
        }

        private void OpenAirport(object parameters)
        {
            if(parameters is Airport selectedAirport)
            {
                OpenAirportRequest?.Invoke(selectedAirport);
            }
        }
    }
}
