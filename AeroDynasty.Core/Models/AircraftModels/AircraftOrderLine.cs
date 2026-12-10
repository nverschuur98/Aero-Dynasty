using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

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
                OnPropertyChanged(nameof(FitOutPrice));
                OnPropertyChanged(nameof(TotalPrice));
                OnPropertyChanged(nameof(Description));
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

        /// <summary>The aircraft itself, without the cabin fit-out.</summary>
        public Price UnitPrice => IsUsed ? Listing.AskingPrice : Model.Price;

        /// <summary>What fitting out one cabin costs. Nothing for a used airliner: its cabin is in the price.</summary>
        public Price FitOutPrice => IsUsed ? new Price(0) : new CabinService().GetFitOutCost(Cabin);

        public Price TotalPrice => (UnitPrice + FitOutPrice) * Amount;

        /// <summary>The cabin in words, e.g. "4 first, 24 economy · armchair first seats · movie screen".</summary>
        public string Description
        {
            get
            {
                string cabin = DescribeCabin();

                return IsUsed ? $"Used · {Listing.SellerRegistration} · {cabin}" : cabin;
            }
        }

        /// <summary>When it arrives if ordered today. A used airliner is there at once.</summary>
        public string DeliveryText => IsUsed ? "At once" : FleetService.GetDeliveryDate(Model).ToString("dd-MMM-yyyy");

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

        // Private funcs

        // First class first, then what differs from a standard seat
        private string DescribeCabin()
        {
            List<CabinClass> fitted = Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>()
                .Reverse()
                .Where(c => Cabin.GetSeats(c) > 0)
                .ToList();

            if (fitted.Count == 0)
                return "No passenger seats";

            CabinCatalog catalog = GameData.Instance.CabinCatalog;
            List<string> parts = new List<string>
            {
                string.Join(", ", fitted.Select(c => $"{Cabin.GetSeats(c)} {Name(c)}"))
            };
            List<string> options = new List<string>();

            foreach (CabinClass cabinClass in fitted)
            {
                CabinClassFit fit = Cabin.GetFit(cabinClass);
                SeatType seat = catalog.GetSeatType(cabinClass, fit.SeatTypeId);

                if (seat != catalog.GetSeatType(cabinClass, null))
                    parts.Add($"{seat.Name.ToLower()} {Name(cabinClass)} seats");

                options.AddRange(new[] { fit.TrayId, fit.ScreenId, fit.LightId }
                    .Select(id => catalog.GetOption(id))
                    .Where(o => o != null)
                    .Select(o => o.Name.ToLower()));
            }

            parts.AddRange(options.Distinct());

            return string.Join(" · ", parts);
        }

        private static string Name(CabinClass cabinClass)
        {
            return cabinClass == CabinClass.PremiumEconomy ? "premium economy" : cabinClass.ToString().ToLower();
        }
    }
}
