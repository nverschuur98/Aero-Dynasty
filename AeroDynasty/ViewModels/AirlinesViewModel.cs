using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels
{
    public class AirlinesViewModel : _BaseViewModel
    {
        // Private vars
        private ICollectionView _airlines;
        private string _searchString;

        // Public vars
        public ICollectionView Airlines
        {
            get => _airlines;
            private set
            {
                _airlines = value;
                OnPropertyChanged(nameof(Airlines));
            }
        }
        public string SearchString
        {
            get => _searchString;
            set
            {
                _searchString = value;
                OnPropertyChanged(nameof(SearchString));
                Airlines.Refresh();
            }
        }

        // The table rows behind the view, kept so Refresh can update them in place.
        private readonly List<AirlineRowViewModel> _rows;
        private int _countedMonth;

        // Commands

        // Constructor
        public AirlinesViewModel()
        {
            //Get all airlines, as table rows
            _rows = GameData.Instance.Airlines
                .Select(a => new AirlineRowViewModel(a, GameData.Instance.UserData.Airline))
                .ToList();
            _countedMonth = GameState.Instance.CurrentDate.Month;

            Airlines = CollectionViewSource.GetDefaultView(_rows);
            Airlines.Filter = FilterAirlines;

            //Apply sorting by name
            Airlines.SortDescriptions.Add(new SortDescription(nameof(AirlineRowViewModel.Name), ListSortDirection.Ascending));
        }

        // Private funcs
        private bool FilterAirlines(object item)
        {

            // Check if the item is an airline row.
            if (!(item is AirlineRowViewModel row))
            {
                return false;
            }
            Airline airline = row.Airline;

            // If the search string is null or empty, no filtering is applied, so all items pass.
            if (string.IsNullOrEmpty(SearchString))
            {
                return true;
            }

            // Check if the airline's name or country name contains the search string.
            return airline.Name?.IndexOf(SearchString, StringComparison.InvariantCultureIgnoreCase) >= 0 ||
                airline.Country.Name?.IndexOf(SearchString, StringComparison.InvariantCultureIgnoreCase) >= 0;
        }
           
        // Public funcs

        /// <summary>Called by the view on every game tick while it is on screen.</summary>
        public void Refresh()
        {
            bool newMonth = _countedMonth != GameState.Instance.CurrentDate.Month;
            _countedMonth = GameState.Instance.CurrentDate.Month;

            foreach (AirlineRowViewModel row in _rows)
            {
                row.UpdateLive();
                if (newMonth)
                    row.UpdateCounts();
            }
        }

        // Commando handling
    }
}
