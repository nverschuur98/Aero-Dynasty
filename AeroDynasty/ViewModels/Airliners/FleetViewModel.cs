using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    public class FleetViewModel : _BaseViewModel
    {
        // Private vars
        private ICollectionView _fleet;

        // Public vars
        public ICollectionView Fleet
        {
            get => _fleet;
            set
            {
                _fleet = value;
                OnPropertyChanged(nameof(Fleet));
            }
        }

        /// <summary>
        /// Seat columns to leave out: a cabin class gets its column only once the player has unlocked it.
        /// The keys match the RecordColumn keys in FleetView.xaml (the CabinClass names).
        /// </summary>
        public IReadOnlyList<string> HiddenSeatColumns { get; }

        // Commands

        // Constructor
        public FleetViewModel()
        {
            Airline player = GameData.Instance.UserData.Airline;

            HiddenSeatColumns = Enum.GetValues(typeof(CabinClass))
                .Cast<CabinClass>()
                .Where(c => !player.UnlockedCabinClasses.Contains(c))
                .Select(c => c.ToString())
                .ToList();

            // Get the fleet from gamedata, as table rows
            Fleet = CollectionViewSource.GetDefaultView(GameData.Instance.Airliners
                .Where(a => a.Owner == player)
                .Select(a => new FleetRowViewModel(a))
                .OrderBy(r => r.Registration)
                .ToList());
        }

        // Private funcs

        // Public funcs

        // Command handling

    }
}
