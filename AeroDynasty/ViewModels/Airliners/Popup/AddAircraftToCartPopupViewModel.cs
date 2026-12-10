using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners.Popup
{
    public class AddAircraftToCartPopupViewModel : _BaseViewModel
    {
        // Private vars
        private AircraftModel _aircraftModel;
        private int _selectedAmount;

        // Public vars
        public int SelectedAmount
        {
            get => _selectedAmount;
            set
            {
                _selectedAmount = value;
                OnPropertyChanged(nameof(SelectedAmount));
                OnPropertyChanged(nameof(TotalAmount));
            }
        }
        public Price TotalAmount { get => new Price(AircraftModel.Price.Amount * SelectedAmount); }
        public AircraftModel AircraftModel
        {
            get => _aircraftModel;
            set
            {
                _aircraftModel = value;
                OnPropertyChanged(nameof(AircraftModel));
            }
        }

        // Commands and Events
        public ICommand AddCommand { get; }
        public ICommand CancelCommand { get; }
        public event Action<AircraftOrderLine> AddCartItemRequest;
        public event Action CloseRequest;

        // Constructor
        public AddAircraftToCartPopupViewModel(AircraftModel aircraftModel)
        {
            AircraftModel = aircraftModel;
            SelectedAmount = 1;

            // Bind commands to actions
            AddCommand = new RelayCommand(Add);
            CancelCommand = new RelayCommand(Cancel);
        }

        // Private funcs

        // Public funcs

        // Command handling
        private void Add()
        {
            AddCartItemRequest?.Invoke(new AircraftOrderLine(AircraftModel, CabinLayout.CreateDefault(AircraftModel), SelectedAmount));
            CloseRequest?.Invoke();
        }

        private void Cancel()
        {
            CloseRequest?.Invoke();
        }
    }
}
