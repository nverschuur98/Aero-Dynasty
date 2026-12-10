using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>
    /// One row of the used market table: either one listing, or the heading of a family
    /// (<see cref="IsFamily"/>) that folds its listings and summarises them. The columns about the type are
    /// those of the manufacturer page (<see cref="Spec"/>); seats, price and the airframe's history are the
    /// listing's own. A value it does not have reads as a dash.
    /// </summary>
    public class UsedListingRowViewModel : _BaseViewModel
    {
        private const string Nothing = "–";

        private bool _isExpanded = true;
        private bool _isInBasket;
        private bool _isVariant;
        private readonly List<UsedListingRowViewModel> _variants;

        /// <summary>The listing of this row; null on a family heading.</summary>
        public UsedAircraftListing Listing { get; }

        /// <summary>The listings folded under a family heading, as rows; empty on a listing row.</summary>
        public IReadOnlyList<UsedListingRowViewModel> Variants => _variants;

        /// <summary>The type's figures, or their spread on a family heading.</summary>
        public AircraftRowViewModel Spec { get; }

        public bool IsFamily => Listing == null;
        public bool IsAircraft => !IsFamily;

        /// <summary>True for a listing shown under a family heading.</summary>
        public bool IsVariant
        {
            get => _isVariant;
            set { _isVariant = value; OnPropertyChanged(nameof(IsVariant)); }
        }

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                _isExpanded = value;
                OnPropertyChanged(nameof(IsExpanded));
                OnPropertyChanged(nameof(Chevron));
            }
        }

        public string Chevron => !IsFamily ? string.Empty : IsExpanded ? "▾" : "▸";

        /// <summary>The type (or family); the registration it flies under now is the line below.</summary>
        public string Name { get; }
        public string Detail { get; }
        public string Manufacturer { get; }

        public string Seats { get; }
        public string Built { get; }
        public string Age { get; }
        public string Km { get; }
        public string Price { get; }
        /// <summary>Written before <see cref="Price"/>: the currency symbol, with "from" on a family heading.</summary>
        public string PricePrefix { get; }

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

        /// <summary>One listing.</summary>
        public UsedListingRowViewModel(UsedAircraftListing listing)
        {
            Listing = listing;
            _variants = new List<UsedListingRowViewModel>();
            Spec = new AircraftRowViewModel(listing.Model, false);

            Name = listing.Model.Name;
            Detail = listing.SellerRegistration;
            Manufacturer = listing.Model.Manufacturer.Name;

            Seats = Number(listing.Cabin.TotalSeats);
            Built = Year(listing.ProductionDate);
            Age = Years(GetAge(listing));
            Km = Number(listing.KmFlown);
            PricePrefix = listing.AskingPrice.Currency.Symbol;
            Price = Number(listing.AskingPrice.Amount);
        }

        /// <summary>A family heading: each column shows the spread of the listings under it.</summary>
        public UsedListingRowViewModel(string family, IReadOnlyList<UsedListingRowViewModel> variants)
        {
            _variants = variants.ToList();

            List<UsedAircraftListing> listings = variants.Select(v => v.Listing).ToList();
            List<AircraftModel> models = listings.Select(l => l.Model).Distinct().ToList();
            Spec = new AircraftRowViewModel(family, models);

            Name = family;
            Detail = string.Format(CultureInfo.CurrentCulture, "{0} offered", listings.Count);
            Manufacturer = models[0].Manufacturer.Name;

            Seats = Spread(listings.Select(l => (double)l.Cabin.TotalSeats).Where(s => s > 0), Number);
            Built = Spread(listings.Select(l => (double)l.ProductionDate.Year), y => y.ToString(CultureInfo.CurrentCulture));
            Age = Spread(listings.Select(l => (double)GetAge(l)), a => a.ToString(CultureInfo.CurrentCulture)) + " years";
            Km = Spread(listings.Select(l => l.KmFlown), Number);

            var cheapest = listings.OrderBy(l => l.AskingPrice.Amount).First().AskingPrice;
            PricePrefix = "from " + cheapest.Currency.Symbol;
            Price = Number(cheapest.Amount);
        }

        // Whole years since it was built
        private static int GetAge(UsedAircraftListing listing)
        {
            DateTime now = GameState.Instance.CurrentDate;
            int years = now.Year - listing.ProductionDate.Year;
            if (years > 0 && now < listing.ProductionDate.AddYears(years))
                years--;

            return Math.Max(0, years);
        }

        private static string Years(int years) => years == 0 ? "< 1 year" : years == 1 ? "1 year" : $"{years} years";

        private static string Year(DateTime date) => date.Year.ToString(CultureInfo.CurrentCulture);

        private static string Number(double value) => value > 0 ? value.ToString("N0", CultureInfo.CurrentCulture) : Nothing;

        // "lowest–highest", or the one value when they are all the same
        private static string Spread(IEnumerable<double> values, Func<double, string> format)
        {
            List<double> present = values.ToList();
            if (present.Count == 0)
                return Nothing;

            string low = format(present.Min());
            string high = format(present.Max());

            return low == high ? low : low + "–" + high;
        }
    }
}
