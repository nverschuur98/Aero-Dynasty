using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>One paid aircraft that has not arrived, in the "On order" table.</summary>
    public class OnOrderRowViewModel
    {
        public string ModelName { get; }
        public string CabinText { get; }
        public string OrderedText { get; }
        public string DeliveryText { get; }

        public OnOrderRowViewModel(AircraftOnOrder order)
        {
            ModelName = order.Model.Name;
            CabinText = order.Cabin.TotalSeats > 0 ? CabinPresentation.ClassCounts(order.Cabin) : "–";
            OrderedText = order.OrderedOn.ToString("dd-MMM-yyyy");
            DeliveryText = order.DeliveryDate.ToString("dd-MMM-yyyy");
        }
    }

    public class FleetViewModel : _BaseViewModel
    {
        // Private vars
        private readonly Airline _player = GameData.Instance.UserData.Airline;
        private ICollectionView _fleet;
        private IReadOnlyList<OnOrderRowViewModel> _onOrder;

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

        /// <summary>The next delivery first.</summary>
        public IReadOnlyList<OnOrderRowViewModel> OnOrder
        {
            get => _onOrder;
            private set
            {
                _onOrder = value;
                OnPropertyChanged(nameof(OnOrder));
                OnPropertyChanged(nameof(HasOrders));
            }
        }

        public bool HasOrders => OnOrder.Count > 0;

        // Commands

        // Constructor
        public FleetViewModel()
        {
            HiddenSeatColumns = Enum.GetValues(typeof(CabinClass))
                .Cast<CabinClass>()
                .Where(c => !_player.UnlockedCabinClasses.Contains(c))
                .Select(c => c.ToString())
                .ToList();

            Load();

            // An aircraft can be delivered or bought while the page is open. A weak subscription, because
            // the list outlives every page.
            CollectionChangedEventManager.AddHandler(GameData.Instance.Airliners, OnAirlinersChanged);
        }

        // Private funcs
        private void Load()
        {
            // Get the fleet from gamedata, as table rows
            Fleet = CollectionViewSource.GetDefaultView(GameData.Instance.Airliners
                .Where(a => a.Owner == _player)
                .Select(a => new FleetRowViewModel(a))
                .OrderBy(r => r.Registration)
                .ToList());

            OnOrder = _player.OnOrder
                .OrderBy(o => o.DeliveryDate)
                .Select(o => new OnOrderRowViewModel(o))
                .ToList();
        }

        private void OnAirlinersChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            Load();
        }

        // Public funcs

        // Command handling

    }
}
