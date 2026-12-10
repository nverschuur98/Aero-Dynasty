using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Models.AircraftModels
{
    /// <summary>
    /// One line of an aircraft order: either a number of new aircraft with the same cabin, or one used
    /// airliner from the market.
    /// </summary>
    public class AircraftOrderLine : _BaseModel
    {
        // Private vars
        private int _amount;
        private CabinLayout _cabin;

        // Public vars
        public AircraftModel Model { get; }

        /// <summary>The used airliner being bought; null for new aircraft.</summary>
        public UsedAircraftListing Listing { get; }
        public bool IsUsed => Listing != null;

        /// <summary>A new passenger aircraft: a used one comes as it is, a freighter has no cabin.</summary>
        public bool CanConfigure => !IsUsed && Model.SeatsAbreast > 0;

        public CabinLayout Cabin
        {
            get => _cabin;
            set
            {
                _cabin = value;
                OnPropertyChanged(nameof(Cabin));
                OnPropertyChanged(nameof(UnitPrice));
                OnPropertyChanged(nameof(TotalPrice));
            }
        }

        /// <summary>Always 1 for a used airliner: there is only the one.</summary>
        public int Amount
        {
            get => _amount;
            set
            {
                _amount = IsUsed ? 1 : value;
                OnPropertyChanged(nameof(Amount));
                OnPropertyChanged(nameof(TotalPrice));
            }
        }

        // The cabin fit-out is not charged yet: it comes with the configurator.
        public Price UnitPrice => IsUsed ? Listing.AskingPrice : Model.Price;
        public Price TotalPrice => UnitPrice * Amount;

        // Constructors
        public AircraftOrderLine(AircraftModel model, CabinLayout cabin, int amount)
        {
            Model = model;
            _cabin = cabin;
            Amount = amount;
        }

        public AircraftOrderLine(UsedAircraftListing listing)
        {
            Listing = listing;
            Model = listing.Model;
            _cabin = listing.Cabin;
            Amount = 1;
        }
    }
}
