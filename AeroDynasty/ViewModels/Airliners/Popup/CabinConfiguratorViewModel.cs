using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Shared;

namespace AeroDynasty.ViewModels.Airliners.Popup
{
    /// <summary>An entry of the saved configurations dropdown; no cabin for "Custom, not saved".</summary>
    public class ConfigurationChoice
    {
        public string Name { get; set; }
        public string Label { get; set; }
        public CabinLayout Cabin { get; set; }
    }

    /// <summary>A line of the review table: one class, or the total.</summary>
    public class CabinReviewRow
    {
        private const string Nothing = "–";

        public Brush Colour { get; set; }
        public string Class { get; set; }
        public string Rows { get; set; } = Nothing;
        public string Seats { get; set; } = Nothing;
        public string Seat { get; set; }
        public string Tray { get; set; }
        public string Screen { get; set; }
        public string Light { get; set; }
        public string ExtraPerSeat { get; set; }
        public string FitOut { get; set; } = Nothing;
    }

    /// <summary>The popup that fits the cabin of new aircraft before they go in the basket.</summary>
    public class CabinConfiguratorViewModel : _BaseViewModel
    {
        // Private vars
        private readonly ICabinService _cabins = new CabinService();
        private readonly Airline _airline = GameData.Instance.UserData.Airline;
        private readonly ConfigurationChoice _custom = new ConfigurationChoice { Label = "Custom, not saved" };
        private ConfigurationChoice _selectedConfiguration;
        private string _newName;
        private int _quantity = 1;
        private readonly AircraftOrderLine _line;
        private readonly Action _closed;

        // Public vars
        public AircraftModel Model { get; }
        public CabinLayout Layout { get; private set; }

        /// <summary>One panel per cabin class the airline may sell, front of the aircraft first.</summary>
        public IReadOnlyList<CabinClassPanelViewModel> Panels { get; }

        public IReadOnlyList<ConfigurationChoice> Configurations { get; private set; }

        public ConfigurationChoice SelectedConfiguration
        {
            get => _selectedConfiguration;
            set
            {
                // A dropdown hands back null while its list is being swapped; that is not a choice
                if (value == null || value == _selectedConfiguration)
                    return;

                if (value.Cabin != null)
                    Apply(value.Cabin);
                else
                    OnPropertyChanged(nameof(SelectedConfiguration));
            }
        }

        public string NewName
        {
            get => _newName;
            set { _newName = value; OnPropertyChanged(nameof(NewName)); }
        }

        /// <summary>Whether the name field for saving this cabin is open.</summary>
        public bool IsNaming { get; private set; }

        public int CabinLength => Model.CabinLength;
        public IReadOnlyList<CabinMapSection> CabinSections { get; private set; }
        public string FreeText { get; private set; }

        public string SummaryText => $"{Layout.TotalSeats:N0} seats · fit-out {FitOutText}";
        public string FitOutText => Money(_cabins.GetFitOutCost(Layout));
        public string PriceText => Money(Model.Price + _cabins.GetFitOutCost(Layout));

        /// <summary>Why this cabin cannot be ordered; null when it can.</summary>
        public string LayoutProblem { get; private set; }
        public bool IsLayoutValid => LayoutProblem == null;

        // The review step

        public IReadOnlyList<CabinReviewRow> ReviewRows { get; private set; }

        public string ConfigurationText
        {
            get
            {
                string name = _selectedConfiguration.Name ?? "Custom";

                return $"{name} ({CabinPresentation.ClassCounts(Layout)})";
            }
        }

        public string DeliveryText => FleetService.GetDeliveryDate(Model).ToString("dd-MMM-yyyy");

        public int Quantity
        {
            get => _quantity;
            set
            {
                _quantity = Math.Max(1, value);
                OnPropertyChanged(nameof(Quantity));
                OnPropertyChanged(nameof(TotalText));
            }
        }

        public string ListPriceText => Money(Model.Price);
        public string TotalText => Money((Model.Price + _cabins.GetFitOutCost(Layout)) * Quantity);

        /// <summary>What finishing does: a new line, or the basket line being configured.</summary>
        public string FinishLabel => _line == null ? "Add to basket" : "Update basket";

        // Commands
        public ICommand SaveAsCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand FinishCommand { get; }
        public ICommand CancelCommand { get; }

        // Constructor
        public CabinConfiguratorViewModel(AircraftModel model, AircraftOrderLine line = null, Action closed = null)
        {
            Model = model;
            _line = line;
            _closed = closed;
            _quantity = line?.Amount ?? 1;

            Panels = CabinClassInfo.ConfigOrder
                .Where(c => _airline.UnlockedCabinClasses.Contains(c))
                .Select(c => new CabinClassPanelViewModel(_airline, c))
                .ToList();

            foreach (CabinClassPanelViewModel panel in Panels)
                panel.Changed += Recalculate;

            SaveAsCommand = new RelayCommand(ToggleNaming);
            SaveCommand = new RelayCommand(Save);
            FinishCommand = new RelayCommand(Finish);
            CancelCommand = new RelayCommand(Close);

            Apply(line?.Cabin ?? CabinLayout.CreateDefault(model));

            // Open on the frontmost class that has seats
            CabinClassPanelViewModel open = Panels.FirstOrDefault(p => p.Seats > 0) ?? Panels.FirstOrDefault();
            if (open != null)
                open.IsSelected = true;
        }

        // Public funcs

        /// <summary>Opens the configurator. A freighter has no cabin to fit: it goes straight in the basket.</summary>
        public static void Show(AircraftModel model)
        {
            if (model.SeatsAbreast == 0)
            {
                GameData.Instance.UserData.Basket.AddNew(model, CabinLayout.CreateDefault(model), 1);
                return;
            }

            ModalService.Instance.Show($"Configure {model.Name}", new CabinConfiguratorViewModel(model), true);
        }

        /// <summary>Opens the configurator on a basket line; <paramref name="closed"/> runs after Cancel or Finish.</summary>
        public static void Edit(AircraftOrderLine line, Action closed)
        {
            ModalService.Instance.Show($"Configure {line.Model.Name}",
                new CabinConfiguratorViewModel(line.Model, line, closed), true);
        }

        // Private funcs
        private void Apply(CabinLayout layout)
        {
            foreach (CabinClassPanelViewModel panel in Panels)
            {
                CabinClassFit fit = layout.GetFit(panel.CabinClass);
                int abreast = _cabins.GetAbreast(Model, panel.CabinClass, fit);
                panel.Load(fit, (layout.GetSeats(panel.CabinClass) + abreast - 1) / abreast);
            }

            Recalculate();
        }

        private static SeatType SeatOf(CabinClassPanelViewModel panel)
        {
            return GameData.Instance.CabinCatalog.GetSeatType(panel.CabinClass, panel.Seat.Id);
        }

        private void Recalculate()
        {
            Dictionary<CabinClassPanelViewModel, int> rows = Panels.ToDictionary(p => p, p => Math.Max(0, p.Rows));

            int LengthUsed() => Panels.Sum(p => rows[p] * SeatOf(p).RowLength);

            // A longer seat can push the cabin over its length: rows come off from the back
            foreach (CabinClassPanelViewModel panel in Panels.Reverse())
                while (rows[panel] > 0 && LengthUsed() > Model.CabinLength)
                    rows[panel]--;

            // The last row of a class may be part full: the model's certified seats are the limit
            var seats = new Dictionary<CabinClassPanelViewModel, int>();
            var abreast = new Dictionary<CabinClassPanelViewModel, int>();
            int total = 0;

            foreach (CabinClassPanelViewModel panel in Panels)
            {
                abreast[panel] = _cabins.GetAbreast(Model, panel.CabinClass, panel.Fit);
                seats[panel] = Math.Min(rows[panel] * abreast[panel], Model.maxPax - total);
                rows[panel] = (seats[panel] + abreast[panel] - 1) / abreast[panel];
                total += seats[panel];
            }

            int free = Model.CabinLength - LengthUsed();

            foreach (CabinClassPanelViewModel panel in Panels)
            {
                int byLength = Math.Max(0, free / SeatOf(panel).RowLength);
                int bySeats = (Model.maxPax - total + abreast[panel] - 1) / abreast[panel];
                panel.Update(rows[panel], seats[panel], rows[panel] + Math.Min(byLength, bySeats),
                    abreast[panel], SeatOf(panel).RowLength);
            }

            Layout = new CabinLayout(
                c => Panels.Where(p => p.CabinClass == c).Select(p => seats[p]).FirstOrDefault(),
                c => Panels.FirstOrDefault(p => p.CabinClass == c)?.Fit);

            CabinSections = CabinPresentation.Sections(Model, Layout);
            FreeText = $"{free:N0} cm free";
            LayoutProblem = _cabins.CheckLayout(_airline, Model, Layout);

            ReviewRows = BuildReviewRows();
            RefreshConfigurations();

            // Everything shown follows from the layout
            OnPropertyChanged(string.Empty);
        }

        private IReadOnlyList<CabinReviewRow> BuildReviewRows()
        {
            var rows = new List<CabinReviewRow>();

            foreach (CabinClassPanelViewModel panel in Panels)
            {
                if (panel.Seats == 0)
                {
                    rows.Add(new CabinReviewRow
                    {
                        Colour = panel.Colour,
                        Class = panel.Name,
                        Seat = "Not fitted",
                        Tray = "–",
                        Screen = "–",
                        Light = "–",
                        ExtraPerSeat = "–"
                    });
                    continue;
                }

                Price extra = _cabins.GetSeatExtra(panel.CabinClass, panel.Fit);

                rows.Add(new CabinReviewRow
                {
                    Colour = panel.Colour,
                    Class = panel.Name,
                    Rows = panel.Rows.ToString("N0"),
                    Seats = panel.Seats.ToString("N0"),
                    Seat = panel.Seat.Name,
                    Tray = panel.Tray.Name,
                    Screen = panel.Screen.Name,
                    Light = panel.Light.Name,
                    ExtraPerSeat = Money(extra),
                    FitOut = Money(extra * panel.Seats)
                });
            }

            rows.Add(new CabinReviewRow
            {
                Class = "Total",
                Rows = Panels.Sum(p => p.Rows).ToString("N0"),
                Seats = Layout.TotalSeats.ToString("N0"),
                FitOut = Money(_cabins.GetFitOutCost(Layout))
            });

            return rows;
        }

        // The saved cabins of this model, with the one that matches selected. The list is only replaced
        // when it changes, so the dropdown is not rebuilt on every click.
        private void RefreshConfigurations()
        {
            IReadOnlyList<SavedCabinConfiguration> saved = _cabins.GetSavedConfigurations(_airline, Model);

            if (Configurations == null || Configurations.Count != saved.Count + 1
                || saved.Where((s, i) => Configurations[i + 1].Cabin != s.Cabin).Any())
            {
                Configurations = new[] { _custom }
                    .Concat(saved.Select(s => new ConfigurationChoice
                    {
                        Name = s.Name,
                        Label = $"{s.Name} · {s.Cabin.TotalSeats} seats ({CabinPresentation.ClassCounts(s.Cabin)})",
                        Cabin = s.Cabin
                    }))
                    .ToList();
            }

            _selectedConfiguration = Configurations.FirstOrDefault(c => c.Cabin != null && c.Cabin.SameAs(Layout)) ?? _custom;
        }

        // Command handling
        private void ToggleNaming()
        {
            IsNaming = !IsNaming;
            OnPropertyChanged(nameof(IsNaming));
        }

        private void Save()
        {
            _cabins.SaveConfiguration(_airline, Model, NewName, Layout);
            _newName = null;
            IsNaming = false;

            RefreshConfigurations();
            OnPropertyChanged(string.Empty);
        }

        private void Finish()
        {
            if (!IsLayoutValid)
                return;

            AircraftBasket basket = GameData.Instance.UserData.Basket;

            if (_line != null && basket.Contains(_line))
            {
                _line.Cabin = Layout;
                _line.Amount = Quantity;
            }
            else
            {
                basket.AddNew(Model, Layout, Quantity);
            }

            Close();
        }

        private void Close()
        {
            ModalService.Instance.Close();
            _closed?.Invoke();
        }

        private static string Money(Price price) => price.Currency.FormatWhole(price.Amount);
    }
}
