using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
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

    /// <summary>The popup that fits the cabin of new aircraft before they go in the basket.</summary>
    public class CabinConfiguratorViewModel : _BaseViewModel
    {
        // Private vars
        private readonly ICabinService _cabins = new CabinService();
        private readonly Airline _airline = GameData.Instance.UserData.Airline;
        private readonly ConfigurationChoice _custom = new ConfigurationChoice { Label = "Custom, not saved" };
        private ConfigurationChoice _selectedConfiguration;
        private string _newName;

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

        public int CabinLength => Model.CabinLength;
        public IReadOnlyList<CabinMapSection> CabinSections { get; private set; }
        public IReadOnlyList<BarSegment> LengthSegments { get; private set; }
        public string LengthText { get; private set; }

        public int TotalSeats => Layout.TotalSeats;
        public string FitOutText => Money(_cabins.GetFitOutCost(Layout));
        public string PriceText => Money(Model.Price + _cabins.GetFitOutCost(Layout));

        /// <summary>Why this cabin cannot be ordered; null when it can.</summary>
        public string LayoutProblem { get; private set; }
        public bool IsLayoutValid => LayoutProblem == null;

        // Commands
        public ICommand SaveCommand { get; }
        public ICommand FinishCommand { get; }
        public ICommand CancelCommand { get; }

        // Constructor
        public CabinConfiguratorViewModel(AircraftModel model)
        {
            Model = model;

            Panels = CabinClassInfo.ConfigOrder
                .Where(c => _airline.UnlockedCabinClasses.Contains(c))
                .Select(c => new CabinClassPanelViewModel(_airline, c))
                .ToList();

            foreach (CabinClassPanelViewModel panel in Panels)
                panel.Changed += Recalculate;

            SaveCommand = new RelayCommand(Save);
            FinishCommand = new RelayCommand(Finish);
            CancelCommand = new RelayCommand(Close);

            Apply(CabinLayout.CreateDefault(model));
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
                panel.Update(rows[panel], seats[panel], rows[panel] + Math.Min(byLength, bySeats));
            }

            Layout = new CabinLayout(
                c => Panels.Where(p => p.CabinClass == c).Select(p => seats[p]).FirstOrDefault(),
                c => Panels.FirstOrDefault(p => p.CabinClass == c)?.Fit);

            CabinSections = CabinPresentation.Sections(Model, Layout);
            LengthSegments = new[]
            {
                new BarSegment(Model.CabinLength - free, Application.Current.TryFindResource("AccentBrush") as Brush),
                new BarSegment(free, null)
            };
            LengthText = $"{Model.CabinLength - free:N0} of {Model.CabinLength:N0} cm · {free:N0} cm free";
            LayoutProblem = _cabins.CheckLayout(_airline, Model, Layout);

            RefreshConfigurations();

            // Everything shown follows from the layout
            OnPropertyChanged(string.Empty);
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
        private void Save()
        {
            _cabins.SaveConfiguration(_airline, Model, NewName, Layout);
            _newName = null;

            RefreshConfigurations();
            OnPropertyChanged(string.Empty);
        }

        private void Finish()
        {
            if (!IsLayoutValid)
                return;

            GameData.Instance.UserData.Basket.AddNew(Model, Layout, 1);
            Close();
        }

        private void Close()
        {
            ModalService.Instance.Close();
        }

        private static string Money(Price price) => price.Currency.FormatWhole(price.Amount);
    }
}
