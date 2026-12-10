using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels
{
    /// <summary>
    /// One row of the airlines table. Cash and reputation are re-read on every game tick
    /// (<see cref="UpdateLive"/>); routes, passengers and fleet - which sum over every route - only when a
    /// new month starts (<see cref="UpdateCounts"/>). A count of zero reads as a dash (only the player's
    /// airline operates flights so far).
    /// </summary>
    public class AirlineRowViewModel : _BaseViewModel
    {
        private const string Nothing = "–";

        private static readonly IRouteService _routeService = new RouteService();

        public Airline Airline { get; }
        public string Name => Airline.Name;
        public string CountryName => Airline.Country?.Name;

        /// <summary>This is the player's own airline: marked with a coral edge and a "You" pill.</summary>
        public bool IsPlayer { get; }
        public Brush EdgeBrush => IsPlayer ? Application.Current?.Resources["AccentBrush"] as Brush : null;

        public double Reputation { get; private set; }
        public string CashText { get; private set; }
        public string RoutesText { get; private set; }
        public string PassengersText { get; private set; }
        public string FleetText { get; private set; }

        public AirlineRowViewModel(Airline airline, Airline player)
        {
            Airline = airline;
            IsPlayer = airline == player;
            UpdateLive();
            UpdateCounts();
        }

        public void UpdateLive()
        {
            Reputation = Airline.OverallReputation.Value;
            CashText = Airline.CashBalance.Currency.FormatWhole(Airline.CashBalance.Amount);
            OnPropertyChanged(nameof(Reputation));
            OnPropertyChanged(nameof(CashText));
        }

        public void UpdateCounts()
        {
            int routes = _routeService.GetRoutes(Airline).Count;
            int passengers = _routeService.GetNetworkStatistics(Airline).Last12Months.Passengers;
            int fleet = GameData.Instance.Airliners.Count(a => a.Owner == Airline);

            RoutesText = Format(routes);
            PassengersText = Format(passengers);
            FleetText = Format(fleet);

            OnPropertyChanged(nameof(RoutesText));
            OnPropertyChanged(nameof(PassengersText));
            OnPropertyChanged(nameof(FleetText));
        }

        private static string Format(int value) => value > 0 ? value.ToString("N0", CultureInfo.CurrentCulture) : Nothing;
    }
}
