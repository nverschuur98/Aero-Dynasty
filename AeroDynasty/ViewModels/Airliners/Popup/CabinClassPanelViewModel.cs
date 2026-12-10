using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;

namespace AeroDynasty.ViewModels.Airliners.Popup
{
    /// <summary>One dropdown entry: a seat type or option. A null id is the standard seat, or "None".</summary>
    public class CabinChoice
    {
        public string Id { get; }
        public string Name { get; }
        public string Label { get; }

        public CabinChoice(string id, string name, string label)
        {
            Id = id;
            Name = name;
            Label = label;
        }
    }

    /// <summary>The tab of one cabin class in the configurator: its rows, seat and options.</summary>
    public class CabinClassPanelViewModel : _BaseViewModel
    {
        private int _rows;
        private int _maximumRows;
        private int _seats;
        private CabinChoice _seat;
        private CabinChoice _tray;
        private CabinChoice _screen;
        private CabinChoice _light;

        public CabinClass CabinClass { get; }
        public string Name => CabinClassInfo.Label(CabinClass);
        public Brush Colour => CabinPresentation.ClassBrush(CabinClass);

        public IReadOnlyList<CabinChoice> SeatChoices { get; }
        public IReadOnlyList<CabinChoice> TrayChoices { get; }
        public IReadOnlyList<CabinChoice> ScreenChoices { get; }
        public IReadOnlyList<CabinChoice> LightChoices { get; }

        // A dropdown hands back null while its list is being swapped; that is not a choice
        public CabinChoice Seat { get => _seat; set => Choose(ref _seat, value, nameof(Seat)); }
        public CabinChoice Tray { get => _tray; set => Choose(ref _tray, value, nameof(Tray)); }
        public CabinChoice Screen { get => _screen; set => Choose(ref _screen, value, nameof(Screen)); }
        public CabinChoice Light { get => _light; set => Choose(ref _light, value, nameof(Light)); }

        public int Rows
        {
            get => _rows;
            set
            {
                if (_rows == value)
                    return;

                _rows = value;
                OnPropertyChanged(nameof(Rows));
                Changed?.Invoke();
            }
        }

        /// <summary>As far as the rows can go with the room and seats that are left.</summary>
        public int MaximumRows
        {
            get => _maximumRows;
            private set { _maximumRows = value; OnPropertyChanged(nameof(MaximumRows)); }
        }

        private bool _isSelected;

        /// <summary>Whether this class is the open tab.</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(nameof(IsSelected)); }
        }

        /// <summary>What one row holds and takes up with the chosen seat.</summary>
        public string RowText { get; private set; }

        public int Seats => _seats;
        public string SeatsText => $"{_seats} seats";

        public CabinClassFit Fit => new CabinClassFit(_seat.Id, _tray.Id, _screen.Id, _light.Id);

        /// <summary>The player changed something.</summary>
        public event Action Changed;

        public CabinClassPanelViewModel(Airline airline, CabinClass cabinClass)
        {
            CabinClass = cabinClass;
            ICabinService cabins = new CabinService();
            double inflation = GameData.Instance.GlobalModifiers.InflationIndex;

            // The standard seat is stored as "no seat type", so it needs no data of its own
            string standard = GameData.Instance.CabinCatalog.GetSeatType(cabinClass, null).Id;

            SeatChoices = cabins.GetSeatTypes(airline, cabinClass)
                .Select(s => new CabinChoice(s.Id == standard ? null : s.Id, s.Name,
                    $"{s.Name} · {s.RowLength} cm · {Extra(s.Price * inflation)}"))
                .ToList();
            TrayChoices = Options(cabins, airline, CabinOptionCategory.Tray, inflation);
            ScreenChoices = Options(cabins, airline, CabinOptionCategory.Screen, inflation);
            LightChoices = Options(cabins, airline, CabinOptionCategory.Light, inflation);

            _seat = SeatChoices[0];
            _tray = TrayChoices[0];
            _screen = ScreenChoices[0];
            _light = LightChoices[0];
        }

        /// <summary>Shows a fit without counting it as a change. What is not available falls back to the first choice.</summary>
        public void Load(CabinClassFit fit, int rows)
        {
            _seat = SeatChoices.FirstOrDefault(c => c.Id == fit.SeatTypeId) ?? SeatChoices[0];
            _tray = TrayChoices.FirstOrDefault(c => c.Id == fit.TrayId) ?? TrayChoices[0];
            _screen = ScreenChoices.FirstOrDefault(c => c.Id == fit.ScreenId) ?? ScreenChoices[0];
            _light = LightChoices.FirstOrDefault(c => c.Id == fit.LightId) ?? LightChoices[0];
            _rows = rows;

            OnPropertyChanged(nameof(Seat));
            OnPropertyChanged(nameof(Tray));
            OnPropertyChanged(nameof(Screen));
            OnPropertyChanged(nameof(Light));
            OnPropertyChanged(nameof(Rows));
        }

        /// <summary>What the configurator worked out for this class.</summary>
        public void Update(int rows, int seats, int maximumRows, int abreast, int rowLength)
        {
            RowText = $"{abreast} seats per row · {rowLength} cm per row";
            OnPropertyChanged(nameof(RowText));
            _seats = seats;
            MaximumRows = maximumRows;
            _rows = rows;

            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(Seats));
            OnPropertyChanged(nameof(SeatsText));
        }

        private void Choose(ref CabinChoice field, CabinChoice value, string property)
        {
            if (value == null || field == value)
                return;

            field = value;
            OnPropertyChanged(property);
            Changed?.Invoke();
        }

        private static IReadOnlyList<CabinChoice> Options(ICabinService cabins, Airline airline, CabinOptionCategory category, double inflation)
        {
            return new[] { new CabinChoice(null, "None", "None") }
                .Concat(cabins.GetOptions(airline, category)
                    .Select(o => new CabinChoice(o.Id, o.Name, $"{o.Name} · {Extra(o.Price * inflation)}")))
                .ToList();
        }

        private static string Extra(Price price)
        {
            return price.Amount > 0 ? "+" + price.Currency.FormatWhole(price.Amount) : "included";
        }
    }
}
