using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Models.AircraftModels
{
    /// <summary>One line of an aircraft order: which model and how many. Buying is FleetService.Purchase.</summary>
    public class AircraftCartItem : _BaseModel
    {
        // Private vars
        private int _amount;

        // Public vars
        public AircraftModel AircraftModel { get; set; }

        public int Amount
        {
            get => _amount;
            set
            {
                _amount = value;
                OnPropertyChanged(nameof(Amount));
                OnPropertyChanged(nameof(TotalPrice));
            }
        }

        public Price TotalPrice
        {
            get
            {
                return new Price(Amount * AircraftModel.Price.Amount);
            }
        }

        // Constructor
        public AircraftCartItem(AircraftModel aircraftModel, int amount)
        {
            Amount = amount;
            AircraftModel = aircraftModel;
        }
    }
}
