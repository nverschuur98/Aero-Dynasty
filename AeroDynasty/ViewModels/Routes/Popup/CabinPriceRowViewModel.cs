using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using System;

namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// One cabin's card in the price popup: whether this route offers the cabin, the price being typed,
    /// where it sits against the market rate, and what share of demand that price would win. Only the
    /// price popup's own copy is edited here; nothing touches the Route until RoutePricesViewModel applies it.
    /// </summary>
    public class CabinPriceRowViewModel : _BaseViewModel
    {
        // An asking price this far above the market rate gets a warning.
        private const double _warnAboveMarket = 0.05;

        // Private vars
        private readonly Route _route;
        private bool _isEnabled;
        private double _price;

        // Public vars
        public CabinClass CabinClass { get; }
        public string Code { get; }
        public string Label { get; }

        /// <summary>Whether the owning airline has researched this cabin. A locked cabin is listed but cannot be switched on.</summary>
        public bool IsUnlocked { get; }

        public double CurrentPrice { get; }
        public double MarketPrice { get; }

        /// <summary>Seats this cabin has across the route's scheduled round trips per week, both directions.</summary>
        public string SeatsText { get; }

        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                _isEnabled = value;
                OnPropertyChanged(nameof(IsEnabled));
                RaiseDerived();
            }
        }

        public double Price
        {
            get => _price;
            set
            {
                _price = Math.Round(Math.Max(0, value), 2);
                OnPropertyChanged(nameof(Price));
                RaiseDerived();
            }
        }

        /// <summary>The price field can be edited only for a cabin that is researched and switched on.</summary>
        public bool IsEditable => IsUnlocked && IsEnabled;

        public string CurrentText => "Currently " + Format(CurrentPrice);
        public string MarketText => "market " + Format(MarketPrice);
        public string MarketLabel => "Market rate " + Format(MarketPrice);

        /// <summary>Gauge values; NaN while the cabin is switched off so the new-price marker disappears.</summary>
        public double GaugeNew => IsEditable ? Price : double.NaN;

        /// <summary>Share of demand won now and at the typed price, e.g. "100% to 91%" (just "91%" when unchanged).</summary>
        public string DemandText
        {
            get
            {
                double now = _route.GetDemandMultiplier(CabinClass, new Price(CurrentPrice)) * 100;
                double typed = _route.GetDemandMultiplier(CabinClass, new Price(Price)) * 100;

                return Math.Abs(now - typed) < 0.5 ? $"{typed:0}%" : $"{now:0}% to {typed:0}%";
            }
        }

        /// <summary>A warning when the typed price is well above the market rate, otherwise null.</summary>
        public string NoticeText
        {
            get
            {
                if (!IsEditable || MarketPrice <= 0 || Price <= MarketPrice * (1 + _warnAboveMarket))
                    return null;

                double above = (Price / MarketPrice - 1) * 100;
                double captured = _route.GetDemandMultiplier(CabinClass, new Price(Price)) * 100;

                return $"Priced {above:0}% above the market rate. You win {captured:0}% of demand at this price.";
            }
        }

        // Constructor
        public CabinPriceRowViewModel(Route route, CabinClass cabinClass, string seatsText)
        {
            _route = route;
            CabinClass = cabinClass;
            Code = CabinClassInfo.Code(cabinClass);
            Label = CabinClassInfo.Label(cabinClass);
            SeatsText = seatsText;

            IsUnlocked = cabinClass == CabinClass.Economy || route.Owner.UnlockedCabinClasses.Contains(cabinClass);
            CurrentPrice = route.GetTicketPrice(cabinClass).Amount;
            MarketPrice = route.GetTargetTicketPrice(cabinClass).Amount;

            _isEnabled = route.IsClassEnabled(cabinClass);
            _price = CurrentPrice;
        }

        // Public funcs

        /// <summary>Put the typed price back to what the route charges now.</summary>
        public void Reset()
        {
            Price = CurrentPrice;
        }

        // Private funcs
        private static string Format(double amount) => new Price(amount).ToString();

        private void RaiseDerived()
        {
            OnPropertyChanged(nameof(IsEditable));
            OnPropertyChanged(nameof(GaugeNew));
            OnPropertyChanged(nameof(DemandText));
            OnPropertyChanged(nameof(NoticeText));
        }
    }
}
