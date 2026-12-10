using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using AeroDynasty.Core.Models;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels
{
    public class AirportsViewModel : _BaseViewModel
    {
        //Private vars
        private _BaseViewModel _currentDetailContent;

        //Public vars
        public _BaseViewModel CurrentDetailContent
        {
            get => _currentDetailContent;
            set
            {
                // Detach the outgoing map VM's game-clock subscription so it doesn't leak - GameState
                // is a permanent singleton and would otherwise keep it (and its Refresh() calls) alive
                // for the rest of the session every time the map page is left.
                if (_currentDetailContent is Airports.AirportsMapViewModel oldMap)
                    oldMap.Detach();

                _currentDetailContent = value;
                OnPropertyChanged(nameof(CurrentDetailContent));
                OnPropertyChanged(nameof(IsMapActive));
                OnPropertyChanged(nameof(IsAirportsListActive));
            }
        }

        // Sidebar highlight. Neither lights while drilled into a single airport's detail
        // (AirportViewModel), which is reachable from both the map and the list.
        public bool IsMapActive => _currentDetailContent is Airports.AirportsMapViewModel;
        public bool IsAirportsListActive => _currentDetailContent is Airports.AirportsViewModel;

        //Commands
        public ICommand NavigateMapCommand { get; }
        public ICommand NavigateAirportsListCommand { get; }

        //Constructor
        public AirportsViewModel()
        {

            // Bind commands
            NavigateMapCommand = new RelayCommand(NavigateMap);
            NavigateAirportsListCommand = new RelayCommand(NavigateAirportsList);
        }

        //Private functions

        // Public funcs

        /// <summary>
        /// Shows the airports map - the default view for this section. Called explicitly by
        /// MainWindowViewModel (rather than from this constructor) so that cross-section navigation
        /// straight to a specific airport (<see cref="ShowAirport"/>) doesn't waste constructing and
        /// immediately discarding a map ViewModel.
        /// </summary>
        public void ShowMap()
        {
            NavigateMap();
        }

        /// <summary>
        /// Jumps directly to a specific airport's detail page, bypassing the map/list. Used for
        /// cross-section navigation (e.g. from MainWindowViewModel when an airport marker is clicked
        /// on a map hosted by a different section).
        /// </summary>
        public void ShowAirport(Airport airport)
        {
            NavigateAirport(airport);
        }

        // Command handling
        private void NavigateMap()
        {
            var content = new Airports.AirportsMapViewModel();
            content.OpenAirportRequest += NavigateAirport;
            CurrentDetailContent = content;
        }

        private void NavigateAirportsList()
        {
            var content = new Airports.AirportsViewModel();
            content.OpenAirportRequest += NavigateAirport;
            CurrentDetailContent = content;
        }

        private void NavigateAirport(Airport airport)
        {
            var content = new Airports.AirportViewModel(airport);
            content.OpenAirportRequest += NavigateAirport;
            CurrentDetailContent = content;
        }
    }
}
