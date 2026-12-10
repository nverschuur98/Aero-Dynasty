using System;
using System.Globalization;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>One listing in the used market table. A figure it does not have reads as a dash.</summary>
    public class UsedListingRowViewModel : _BaseViewModel
    {
        private const string Nothing = "–";

        private bool _isInBasket;

        public UsedAircraftListing Listing { get; }

        public string Registration => Listing.SellerRegistration;
        public string ModelName => Listing.Model.Name;
        public string TypeText => Listing.Model.Type.ToString();

        public string EconomyText => Number(Listing.Cabin.GetSeats(CabinClass.Economy));
        public string PremiumEconomyText => Number(Listing.Cabin.GetSeats(CabinClass.PremiumEconomy));
        public string BusinessText => Number(Listing.Cabin.GetSeats(CabinClass.Business));
        public string FirstText => Number(Listing.Cabin.GetSeats(CabinClass.First));

        /// <summary>What a freighter or mixed aircraft carries; a passenger one shows no figure.</summary>
        public int Cargo => Listing.Model.Type == AircraftType.Passenger ? 0 : Listing.Model.maxCargo;
        public string CargoText => Number(Cargo);

        public string RangeText => Number(Listing.Model.maxRange);
        public string BuiltText => Listing.ProductionDate.Year.ToString(CultureInfo.CurrentCulture);
        public string KmText => Number(Listing.KmFlown);
        public string PriceText => Listing.AskingPrice.Currency.FormatWhole(Listing.AskingPrice.Amount);

        /// <summary>Whole years since it was built.</summary>
        public string AgeText
        {
            get
            {
                DateTime now = GameState.Instance.CurrentDate;
                int years = now.Year - Listing.ProductionDate.Year;
                if (years > 0 && now < Listing.ProductionDate.AddYears(years))
                    years--;

                if (years <= 0)
                    return "< 1 year";

                return years == 1 ? "1 year" : $"{years} years";
            }
        }

        /// <summary>What maintaining it costs on top, for its age and for a type no longer built. 0 = nothing.</summary>
        public double Surcharge { get; }
        public bool IsSurcharged => Surcharge > 0;
        public string SurchargeText => IsSurcharged ? $"+{Surcharge.ToString("P0", CultureInfo.CurrentCulture)}" : Nothing;

        /// <summary>There is only one of it, so once in the basket it cannot be added again.</summary>
        public bool IsInBasket
        {
            get => _isInBasket;
            set
            {
                _isInBasket = value;
                OnPropertyChanged(nameof(IsInBasket));
                OnPropertyChanged(nameof(CanAdd));
            }
        }

        public bool CanAdd => !IsInBasket;

        public UsedListingRowViewModel(UsedAircraftListing listing)
        {
            Listing = listing;

            AirlinerMaintenance maintenance = new FleetService().GetMaintenance(listing.Model, listing.ProductionDate);
            Surcharge = maintenance.AgeFactor * maintenance.ProductionFactor - 1;
        }

        private static string Number(double value) => value > 0 ? value.ToString("N0", CultureInfo.CurrentCulture) : Nothing;
    }
}
