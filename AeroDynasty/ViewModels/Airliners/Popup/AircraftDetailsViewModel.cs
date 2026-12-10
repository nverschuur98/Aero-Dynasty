using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Shared;

namespace AeroDynasty.ViewModels.Airliners.Popup
{
    /// <summary>
    /// The one details screen for an aircraft, wherever it is opened from. The caller says what is shown
    /// (<see cref="AircraftDetails"/>) and, if there is something to do with it, what the main button does.
    /// </summary>
    public class AircraftDetailsViewModel : _BaseViewModel
    {
        /// <summary>A labelled figure. An empty value stays on screen, so the layout never shifts.</summary>
        public class Field
        {
            public string Label { get; }
            public string Value { get; }

            public Field(string label, string value)
            {
                Label = label;
                Value = value ?? string.Empty;
            }
        }

        /// <summary>One fitted cabin class in the cabin table.</summary>
        public class CabinRow
        {
            public Brush Colour { get; set; }
            public string Class { get; set; }
            public int Seats { get; set; }
            public string SeatType { get; set; }
            public string Options { get; set; }
        }

        // Public vars
        public string ModelName { get; }
        public IReadOnlyList<Field> Airframe { get; }
        public IReadOnlyList<Field> Performance { get; }
        public IReadOnlyList<Field> Buying { get; }
        public IReadOnlyList<Field> Operations { get; }

        /// <summary>False for a freighter, which has no cabin to show.</summary>
        public bool HasCabin { get; }
        public string CabinTitle { get; }
        public double CabinLength { get; }
        public IReadOnlyList<CabinMapSection> CabinSections { get; }
        public IReadOnlyList<CabinRow> CabinRows { get; }

        // The footer: with something to do it reads Close + that action, without only Close.
        public string PrimaryLabel { get; }
        public ICommand PrimaryCommand { get; }
        public ICommand SecondaryCommand { get; }

        // Constructor
        public AircraftDetailsViewModel(AircraftDetails details, string actionLabel = null, Action action = null)
        {
            AircraftModel model = details.Model;
            ModelName = model.Name;

            Airframe = new[]
            {
                new Field("Registration", details.Registration),
                new Field("Type", model.Name),
                new Field("Manufacturer", model.Manufacturer.Name),
                new Field("Built", details.ProductionDate?.Year.ToString(CultureInfo.CurrentCulture)),
                new Field("Km flown", details.KmFlown?.ToString("N0", CultureInfo.CurrentCulture))
            };

            var performance = new List<Field>
            {
                new Field("Range", $"{model.maxRange:N0} km"),
                new Field("Cruise speed", $"{model.CruisingSpeed:N0} km/h"),
                new Field("Runway needed", $"{model.minRunwayLength:N0} m"),
                new Field("Fuel use", $"{model.FuelConsumptionRate:N2} L/km")
            };

            // A freighter has no cabin to show; what it carries is what matters
            if (model.SeatsAbreast == 0)
                performance.Add(new Field("Cargo", $"{model.maxCargo:N0} kg"));

            Performance = performance;

            Price cashAfter = details.Price == null ? null : GameData.Instance.UserData.Airline.CashBalance - details.Price;

            Buying = new[]
            {
                new Field("Price", Money(details.Price)),
                new Field("Delivery", details.Delivery),
                new Field("Cash after buying", Money(cashAfter))
            };

            Operations = new[]
            {
                new Field("Status", details.Status),
                new Field("Owner", details.Owner),
                new Field("Maintenance per block hour", Money(details.MaintenancePerBlockHour)),
                new Field("Age surcharge", details.AgeFactor == null ? null : $"+{details.AgeFactor.Value - 1:P0}")
            };

            HasCabin = model.SeatsAbreast > 0 && details.Cabin != null;

            if (HasCabin)
            {
                CabinCatalog catalog = GameData.Instance.CabinCatalog;
                var sections = new List<CabinMapSection>();
                var rows = new List<CabinRow>();

                // Front of the aircraft first, which is also the order a configuration is written in
                foreach (CabinClass cabinClass in CabinClassInfo.ConfigOrder.Where(c => details.Cabin.GetSeats(c) > 0))
                {
                    CabinClassFit fit = details.Cabin.GetFit(cabinClass);
                    SeatType seat = catalog.GetSeatType(cabinClass, fit.SeatTypeId);
                    Brush colour = ClassBrush(cabinClass);
                    string[] options = new[] { fit.TrayId, fit.ScreenId, fit.LightId }
                        .Select(id => catalog.GetOption(id)?.Name)
                        .Where(name => name != null)
                        .ToArray();

                    sections.Add(new CabinMapSection
                    {
                        Label = CabinClassInfo.Label(cabinClass),
                        Seats = details.Cabin.GetSeats(cabinClass),
                        Abreast = Math.Max(1, model.SeatsAbreast + seat.AbreastChange),
                        RowLength = seat.RowLength,
                        Fill = colour
                    });

                    rows.Add(new CabinRow
                    {
                        Colour = colour,
                        Class = CabinClassInfo.Label(cabinClass),
                        Seats = details.Cabin.GetSeats(cabinClass),
                        SeatType = seat.Name,
                        Options = options.Length == 0 ? "None" : string.Join(", ", options)
                    });
                }

                CabinTitle = $"Cabin · {details.Cabin.TotalSeats} seats";
                CabinLength = model.CabinLength;
                CabinSections = sections;
                CabinRows = rows;
            }

            ICommand close = new RelayCommand(() => ModalService.Instance.Close());

            if (action == null)
            {
                PrimaryLabel = "Close";
                PrimaryCommand = close;
            }
            else
            {
                PrimaryLabel = actionLabel;
                SecondaryCommand = close;
                // Closed first: the action may well open a popup of its own
                PrimaryCommand = new RelayCommand(() =>
                {
                    ModalService.Instance.Close();
                    action();
                });
            }
        }

        // Public funcs

        /// <summary>Opens the popup.</summary>
        public static void Show(AircraftDetails details, string actionLabel = null, Action action = null)
        {
            ModalService.Instance.Show("Aircraft details", new AircraftDetailsViewModel(details, actionLabel, action));
        }

        // Private funcs
        private static string Money(Price price) => price == null ? null : price.Currency.FormatWhole(price.Amount);

        private static Brush ClassBrush(CabinClass cabinClass)
        {
            return Application.Current.TryFindResource($"Cabin{cabinClass}Brush") as Brush ?? Brushes.Gray;
        }
    }
}
