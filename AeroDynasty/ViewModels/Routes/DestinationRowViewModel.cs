using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.WPF.Views.Shared;
using System.Collections.Generic;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One candidate destination in the create-route page's ranking: how far, how much demand there is,
    /// how many other airlines already fly it, and how many of the player's airliners could fly it.
    /// </summary>
    public class DestinationRowViewModel : _BaseViewModel
    {
        private bool _isSelected;

        public Airport Airport { get; }
        public string Code => Airport.ICAO;
        public string Place => Airport.Name;

        /// <summary>"Cardiff, United Kingdom" (just the country when the airport has no town on record).</summary>
        public string Where => string.IsNullOrWhiteSpace(Airport.Town) ? Airport.Country?.Name : Airport.Town + ", " + Airport.Country?.Name;
        public string DistanceText { get; }
        public string DemandText { get; }

        /// <summary>A bar sized against the biggest demand in the list.</summary>
        public IReadOnlyList<BarSegment> DemandSegments { get; }

        public string RivalsText { get; }

        /// <summary>e.g. "2 of 3" airliners that can fly it; "-" when the player has no airliners yet.</summary>
        public string FleetFitText { get; }

        /// <summary>True when every owned airliner (and there is at least one) can fly it.</summary>
        public bool FitsWholeFleet { get; }

        /// <summary>The player already flies this pair; shown greyed, and creating it is blocked.</summary>
        public bool IsServed { get; }

        /// <summary>The coral edge that marks the chosen destination in the table.</summary>
        public System.Windows.Media.Brush EdgeBrush => _isSelected ? System.Windows.Application.Current?.Resources["AccentBrush"] as System.Windows.Media.Brush : null;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
                OnPropertyChanged(nameof(EdgeBrush));
            }
        }

        public DestinationRowViewModel(Airport airport, double distanceKm, double weeklyDemand, double biggestDemand,
            int rivals, int fitting, int owned, bool isServed, System.Windows.Media.Brush barBrush, System.Windows.Media.Brush trackBrush)
        {
            Airport = airport;
            DistanceText = $"{distanceKm:N0} km";
            DemandText = weeklyDemand.ToString("N0");

            double share = biggestDemand > 0 ? weeklyDemand / biggestDemand * 100 : 0;
            DemandSegments = new List<BarSegment>
            {
                new BarSegment(System.Math.Max(0.01, share), barBrush),
                new BarSegment(System.Math.Max(0.01, 100 - share), trackBrush)
            };

            RivalsText = rivals == 0 ? "none" : rivals == 1 ? "1 rival" : $"{rivals} rivals";
            FleetFitText = owned == 0 ? "-" : $"{fitting} of {owned}";
            FitsWholeFleet = owned > 0 && fitting == owned;
            IsServed = isServed;
        }
    }
}
