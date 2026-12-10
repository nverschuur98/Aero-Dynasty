using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Airports
{
    public class AirportViewModel : _BaseViewModel
    {
        // Private vars
        private Airport _airport;

        // Public vars
        public Airport Airport
        {
            get => _airport;
            set
            {
                _airport = value;
                OnPropertyChanged(nameof(Airport));
            }
        }

        public ICollectionView DestinationAirports { get; set; }
        public IReadOnlyList<DemandRowViewModel> DailyDemandAirports { get; set; }
        public IReadOnlyList<RunwayRowViewModel> Runways { get; set; }

        // Commands
        public ICommand OpenAirportCommand { get; }
        public event Action<Airport> OpenAirportRequest;

        // Constructor
        public AirportViewModel(Airport airport)
        {
            Airport = airport;

            // Create a collection from the filtered list
            var airportCollection = new ObservableCollection<Airport>(
                GameData.Instance.Routes
                    .Where(r => r.Origin == Airport || r.Destination == Airport)
                    .Select(r => r.Origin == Airport ? r.Destination : r.Origin)
                    .Distinct()
                    .ToList()
            );

            // Assign an ICollectionView that wraps the collection
            DestinationAirports = CollectionViewSource.GetDefaultView(airportCollection);

            // Get airport demands, with the player's market share on the pairs they fly
            var player = GameData.Instance.UserData.Airline;
            var playerRoutes = GameData.Instance.Routes
                .Where(r => r.Owner == player && (r.Origin == Airport || r.Destination == Airport))
                .ToList();

            DailyDemandAirports = RouteDemand.GetRouteDemands(Airport)
                .Cast<RouteDemand>()
                .OrderByDescending(d => d.BaseDemand)
                .Select(d => new DemandRowViewModel(d, playerRoutes.FirstOrDefault(r => r.Origin == d.Destination || r.Destination == d.Destination)))
                .ToList();

            // Runways, checked against the aircraft the player owns
            var playerModels = GameData.Instance.Airliners
                .Where(a => a.Owner == player)
                .Select(a => a.Model)
                .Distinct()
                .ToList();
            Runways = Airport.Runways.Select(r => new RunwayRowViewModel(r, playerModels)).ToList();

            // Bind commands
            OpenAirportCommand = new RelayCommand(OpenAirport);
        }

        // Private funcs

        // Public funcs

        // Command handling
        private void OpenAirport(object parameters)
        {
            // If directly an airport is selected
            if (parameters is Airport selectedAirport)
            {
                OpenAirportRequest?.Invoke(selectedAirport);
            }

            // If a routedemand is selected
            if (parameters is RouteDemand selectedRouteDemand)
            {
                OpenAirportRequest?.Invoke(selectedRouteDemand.Destination);
            }

            // If a row of the demand table is selected
            if (parameters is DemandRowViewModel selectedRow)
            {
                OpenAirportRequest?.Invoke(selectedRow.Demand.Destination);
            }
        }
    }
}
