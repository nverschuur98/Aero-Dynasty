using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>
    /// One row of a manufacturer's aircraft table: either one aircraft model, or the heading of a family
    /// (<see cref="IsFamily"/>) that folds its variants and summarises them. A snapshot taken when the
    /// page is built. A value the aircraft does not have reads as a dash.
    /// </summary>
    public class AircraftRowViewModel : _BaseViewModel
    {
        private const string Nothing = "–";

        private bool _isExpanded = true;
        private readonly List<AircraftRowViewModel> _variants;

        /// <summary>The aircraft of this row; null on a family heading.</summary>
        public AircraftModel Model { get; }

        /// <summary>The rows folded under a family heading; empty on an aircraft row.</summary>
        public IReadOnlyList<AircraftRowViewModel> Variants => _variants;

        public bool IsFamily => Model == null;

        /// <summary>True for a row that is one aircraft, which is what can go in the basket.</summary>
        public bool IsAircraft => !IsFamily;

        /// <summary>True for an aircraft listed under a family heading.</summary>
        public bool IsVariant { get; }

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

        public string Name { get; }
        public string Detail { get; }
        public string Type { get; }
        public string Engine { get; }
        public string Seats { get; }
        public string Cargo { get; }
        public string Range { get; }
        public string Cruise { get; }
        public string Runway { get; }
        public string TakeoffWeight { get; }
        public string Fuel { get; }
        public string FlightCrew { get; }
        public string CabinCrew { get; }
        public string Price { get; }
        /// <summary>Written before <see cref="Price"/>: the currency symbol, with "from" on a family heading.</summary>
        public string PricePrefix { get; }

        /// <summary>One aircraft model.</summary>
        public AircraftRowViewModel(AircraftModel model, bool isVariant)
        {
            Model = model;
            IsVariant = isVariant;
            _variants = new List<AircraftRowViewModel>();

            Name = model.Name;

            Detail = string.Format(CultureInfo.CurrentCulture, "Introduced {0:MMM yyyy}", model.StartDate);
            Type = model.Type.ToString();

            Engine = model.EngineType.ToString();
            Seats = Number(model.maxPax);
            Cargo = Number(model.maxCargo);
            Range = Number(model.maxRange);
            Cruise = Number(model.CruisingSpeed);
            Runway = Number(model.minRunwayLength);
            TakeoffWeight = Tonnes(model.MaximumTakeoffWeight);
            Fuel = Litres(model.FuelConsumptionRate);
            FlightCrew = Number(model.FlightCrew);
            CabinCrew = Number(model.CabinCrew);
            PricePrefix = model.Price.Currency.Symbol;
            Price = Number(model.Price.Amount);
        }

        /// <summary>A family heading: each column shows the spread of its variants.</summary>
        public AircraftRowViewModel(string family, IReadOnlyList<AircraftModel> models)
        {
            _variants = models.Select(m => new AircraftRowViewModel(m, true)).ToList();

            Name = family;
            Detail = string.Format(CultureInfo.CurrentCulture, "{0} variants", models.Count);

            Type = string.Join(", ", models.Select(m => m.Type).Distinct().OrderBy(t => t)
                .Select((t, i) => i == 0 ? t.ToString() : t.ToString().ToLower(CultureInfo.CurrentCulture)));

            List<string> engines = Variants.Select(v => v.Engine).Distinct().ToList();
            Engine = engines.Count == 1 ? engines[0] : "Mixed";

            Seats = Spread(models.Select(m => (double)m.maxPax), Number);
            Cargo = Spread(models.Select(m => (double)m.maxCargo), Number);
            Range = Spread(models.Select(m => m.maxRange), Number);
            Cruise = Spread(models.Select(m => (double)m.CruisingSpeed), Number);
            Runway = Spread(models.Select(m => (double)m.minRunwayLength), Number);
            TakeoffWeight = Spread(models.Select(m => (double)m.MaximumTakeoffWeight), Tonnes);
            Fuel = Spread(models.Select(m => m.FuelConsumptionRate), Litres);
            FlightCrew = Spread(models.Select(m => (double)m.FlightCrew), Number);
            CabinCrew = Spread(models.Select(m => (double)m.CabinCrew), Number);

            var cheapest = models.OrderBy(m => m.Price.Amount).First().Price;
            PricePrefix = "from " + cheapest.Currency.Symbol;
            Price = Number(cheapest.Amount);
        }

        /// <summary>Reorders a family's variants. The table has to be rebuilt to show it.</summary>
        public void SortVariants(Comparison<AircraftModel> comparison)
        {
            _variants.Sort((a, b) => comparison(a.Model, b.Model));
        }

        private static string Number(double value) => value > 0 ? value.ToString("N0", CultureInfo.CurrentCulture) : Nothing;

        private static string Tonnes(double kilograms) => (kilograms / 1000).ToString("N1", CultureInfo.CurrentCulture);

        private static string Litres(double perKilometre) => perKilometre.ToString("N2", CultureInfo.CurrentCulture);

        // "lowest–highest", or the one value when they are all the same. Variants without it (a freighter
        // has no seats) are left out, so the spread is over the ones that do.
        private static string Spread(IEnumerable<double> values, Func<double, string> format)
        {
            List<double> present = values.Where(v => v > 0).ToList();
            if (present.Count == 0)
                return Nothing;

            string low = format(present.Min());
            string high = format(present.Max());

            return low == high ? low : low + "–" + high;
        }
    }
}
