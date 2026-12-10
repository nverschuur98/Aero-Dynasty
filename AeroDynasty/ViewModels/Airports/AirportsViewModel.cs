using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.WPF.Views.Form;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Airports
{
    public class AirportsViewModel : _BaseViewModel
    {
        private const string FilterAll = "All";
        private const string FilterDomestic = "Domestic";

        // Private vars
        private ICollectionView _airports;
        private string _searchString;
        private string _selectedFilter = FilterAll;
        private readonly HashSet<Airport> _domestic;

        // Public vars
        public ICollectionView Airports
        {
            get => _airports;
            private set
            {
                _airports = value;
                OnPropertyChanged(nameof(Airports));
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
        public event Action<Airport> OpenAirportRequest;

        // Constructor
        public AirportsViewModel()
        {
            //Get all airports
            Airports = Airport.GetAirports();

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

            // Apply sorting by Name (ascending)
            Airports.SortDescriptions.Add(new SortDescription(nameof(Airport.Name), ListSortDirection.Ascending));

            // Bind commands
            OpenAirportCommand = new RelayCommand(OpenAirport);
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

        // Public funcs

        // Command handling
        private void OpenAirport(object parameters)
        {
            if(parameters is Airport selectedAirport)
            {
                OpenAirportRequest?.Invoke(selectedAirport);
            }
        }
    }
}
