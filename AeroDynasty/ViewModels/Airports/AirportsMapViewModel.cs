using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Airports
{
    public class AirportsMapViewModel : _BaseViewModel
    {
        // Private vars
        private HashSet<Airport> _lastActiveAirports;

        // Public vars
        public ICollectionView Airports { get; private set; }

        // Commands and events
        public ICommand OpenAirportCommand { get; }
        public event Action<Airport> OpenAirportRequest;

        // Constructor
        public AirportsMapViewModel()
        {
            // Airport.GetAirports() already filters to IsActive (period-based: only open airports)
            Airports = Airport.GetAirports();
            _lastActiveAirports = GetCurrentlyActiveAirports();

            // Bind command
            OpenAirportCommand = new RelayCommand(OpenAirport);

            // Keep the map in sync as airports open/close over time - GameTasks.CheckIsActive updates
            // each Airport's IsActive flag daily; refreshing this view re-evaluates GetAirports()'s
            // IsActive filter against the current state.
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;
        }

        // Private funcs
        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(GameState.CurrentDate))
                return;

            // Airports opening/closing is a rare, date-driven event (most months change nothing at
            // all) - checking every simulated day was adding real, avoidable cost to a tick that
            // already runs every ~250ms while unpaused. Monthly is more than enough granularity.
            if (GameState.Instance.CurrentDate.Day != 1)
                return;

            HashSet<Airport> currentlyActive = GetCurrentlyActiveAirports();

            // Skip the (comparatively expensive - re-filter, re-sort, and now also redraw the whole
            // map, since MapView reacts to Refresh()) view refresh entirely unless something actually
            // changed, rather than paying that cost every month regardless.
            if (currentlyActive.SetEquals(_lastActiveAirports))
                return;

            _lastActiveAirports = currentlyActive;
            Airports.Refresh();
        }

        private static HashSet<Airport> GetCurrentlyActiveAirports()
        {
            return new HashSet<Airport>(GameData.Instance.Airports.Where(a => a.IsActive));
        }

        // Public funcs

        /// <summary>
        /// Stops listening for game-clock ticks. Must be called by whoever owns this ViewModel once it
        /// stops being the active view - GameState.Instance is a permanent singleton, so without this
        /// it would keep this ViewModel (and its Refresh() calls) alive for the rest of the session.
        /// </summary>
        public void Detach()
        {
            GameState.Instance.PropertyChanged -= GameState_PropertyChanged;
        }

        // Command and event handling
        private void OpenAirport(object parameter)
        {
            if (parameter is Airport selectedAirport)
            {
                OpenAirportRequest?.Invoke(selectedAirport);
            }
        }
    }
}
