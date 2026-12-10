using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AeroDynasty.Core.Utilities;
using AeroDynasty.Core.Models;
using AeroDynasty.Core.Models.AircraftModels;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using AeroDynasty.ViewModels.Airliners.Popup;
using AeroDynasty.ViewModels.Shared;
using System.Collections.ObjectModel;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.WPF.Views.Form;

namespace AeroDynasty.ViewModels.Airliners
{
    public class ManufacturerViewModel : _BaseViewModel
    {
        // Private vars
        private Manufacturer _manufacturer;
        // The top level of the table (family headings and lone aircraft), in the order they are shown
        private readonly List<AircraftRowViewModel> _topRows;
        private string _sortedBy;
        private bool _sortDescending;
        private string _searchText;
        private string _filterKey = AllFilter;

        private const string AllFilter = "all";
        private const string PassengerFilter = "passenger";
        private const string CargoFilter = "cargo";
        private const string AffordableFilter = "affordable";

        // What each sortable column sorts on, by the column's sort key. Null means the aircraft has no
        // such figure (a freighter has no seats), which goes to the bottom whichever way it is sorted.
        private static readonly Dictionary<string, Func<AircraftModel, IComparable>> _sortValues =
            new Dictionary<string, Func<AircraftModel, IComparable>>
            {
                { "Name", m => m.Name },
                { "Type", m => m.Type.ToString() },
                { "Engine", m => m.EngineType.ToString() },
                { "Seats", m => m.maxPax > 0 ? (IComparable)m.maxPax : null },
                { "Cargo", m => m.maxCargo > 0 ? (IComparable)m.maxCargo : null },
                { "Range", m => m.maxRange },
                { "Cruise", m => m.CruisingSpeed },
                { "Runway", m => m.minRunwayLength },
                { "TakeoffWeight", m => m.MaximumTakeoffWeight },
                { "Fuel", m => m.FuelConsumptionRate },
                { "FlightCrew", m => m.FlightCrew },
                { "CabinCrew", m => m.CabinCrew },
                { "Price", m => m.Price.Amount },
            };

        // Public vars
        public Manufacturer Manufacturer
        {
            get => _manufacturer;
            set
            {
                _manufacturer = value;
                OnPropertyChanged(nameof(Manufacturer));
            }
        }
        /// <summary>
        /// The orderable aircraft, as the table shows them: family headings with their variants under
        /// them (while unfolded) and the aircraft that have no family mates.
        /// </summary>
        public ObservableCollection<AircraftRowViewModel> AircraftRows { get; }
        /// <summary>The sort key of the sorted column; null while the table is in its starting order.</summary>
        public string SortedBy
        {
            get => _sortedBy;
            private set
            {
                _sortedBy = value;
                OnPropertyChanged(nameof(SortedBy));
            }
        }
        public bool SortDescending
        {
            get => _sortDescending;
            private set
            {
                _sortDescending = value;
                OnPropertyChanged(nameof(SortDescending));
            }
        }
        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value;
                OnPropertyChanged(nameof(SearchText));
                FillAircraftRows();
            }
        }

        public string FilterKey
        {
            get => _filterKey;
            set
            {
                _filterKey = value;
                OnPropertyChanged(nameof(FilterKey));
                FillAircraftRows();
            }
        }

        /// <summary>The filter buttons, each with how many aircraft it leaves.</summary>
        public IReadOnlyList<FilterOption> Filters { get; }

        // Commands
        public ICommand SelectAircraftRowCommand { get; }
        public ICommand AddToBasketCommand { get; }
        public ICommand SortCommand { get; }

        // Constructor
        public ManufacturerViewModel(Manufacturer manufacturer)
        {
            Manufacturer = manufacturer;
            _topRows = BuildTopRows(manufacturer);
            Filters = BuildFilters();
            AircraftRows = new ObservableCollection<AircraftRowViewModel>();
            FillAircraftRows();

            // Bind commands to actions
            SelectAircraftRowCommand = new RelayCommand(SelectAircraftRow);
            SortCommand = new RelayCommand(Sort);
            AddToBasketCommand = new RelayCommand(p =>
            {
                if (p is AircraftRowViewModel row && !row.IsFamily)
                    AddToBasket(row.Model);
            });
        }

        // Private funcs

        // A family with two or more orderable aircraft gets a heading (unfolded to start with); a lone
        // aircraft, or one without a family, is a row of its own. To start with both are in name order,
        // and variants in order of introduction.
        private static List<AircraftRowViewModel> BuildTopRows(Manufacturer manufacturer)
        {
            var groups = new FleetService().GetModelsOnSale()
                .Where(m => m.Manufacturer == manufacturer)
                .GroupBy(m => string.IsNullOrWhiteSpace(m.Family) ? m.Name : m.Family);

            var topRows = new List<AircraftRowViewModel>();

            foreach (var group in groups)
            {
                List<AircraftModel> models = group.OrderBy(m => m.StartDate).ThenBy(m => m.Name).ToList();

                topRows.Add(models.Count > 1
                    ? new AircraftRowViewModel(group.Key, models)
                    : new AircraftRowViewModel(models[0], false));
            }

            return topRows.OrderBy(r => r.Name).ToList();
        }

        private IReadOnlyList<FilterOption> BuildFilters()
        {
            List<AircraftModel> models = _topRows
                .SelectMany(r => r.IsFamily ? r.Variants.Select(v => v.Model) : new[] { r.Model })
                .ToList();

            FilterOption Option(string key, string label) =>
                new FilterOption(key, $"{label} {models.Count(m => MatchesFilter(m, key))}");

            return new[]
            {
                Option(AllFilter, "All"),
                Option(PassengerFilter, "Passenger"),
                Option(CargoFilter, "Cargo"),
                Option(AffordableFilter, "Affordable")
            };
        }

        // A mixed aircraft is both a passenger and a cargo one
        private static bool MatchesFilter(AircraftModel model, string key)
        {
            switch (key)
            {
                case PassengerFilter: return model.Type != AircraftType.Cargo;
                case CargoFilter: return model.Type != AircraftType.Passenger;
                case AffordableFilter: return GameData.Instance.UserData.Airline.SufficientCash(model.Price);
                default: return true;
            }
        }

        private bool IsShown(AircraftRowViewModel row)
        {
            AircraftModel model = row.Model;

            return MatchesFilter(model, FilterKey)
                && (string.IsNullOrWhiteSpace(SearchText)
                    || model.Name.IndexOf(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0
                    || model.Family?.IndexOf(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private void FillAircraftRows()
        {
            AircraftRows.Clear();

            foreach (AircraftRowViewModel row in _topRows)
            {
                if (!row.IsFamily)
                {
                    if (IsShown(row))
                        AircraftRows.Add(row);

                    continue;
                }

                // A heading stays as long as one of its variants is shown
                List<AircraftRowViewModel> variants = row.Variants.Where(IsShown).ToList();
                if (variants.Count == 0)
                    continue;

                AircraftRows.Add(row);

                if (!row.IsExpanded)
                    continue;

                foreach (AircraftRowViewModel variant in variants)
                    AircraftRows.Add(variant);
            }
        }

        private int CompareModels(AircraftModel a, AircraftModel b)
        {
            int result = SortOrder.Compare(_sortValues[SortedBy](a), _sortValues[SortedBy](b), SortDescending);

            return result != 0 ? result : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
        }

        // Rows are inserted and removed in place, so the table keeps its scroll position
        private void ToggleFamily(AircraftRowViewModel family)
        {
            int index = AircraftRows.IndexOf(family);

            if (family.IsExpanded)
            {
                foreach (AircraftRowViewModel variant in family.Variants)
                    AircraftRows.Remove(variant);
            }
            else
            {
                foreach (AircraftRowViewModel variant in family.Variants.Where(IsShown))
                    AircraftRows.Insert(++index, variant);
            }

            family.IsExpanded = !family.IsExpanded;
        }

        // Command handling
        // A second click on the same heading turns the order round. Variants are sorted inside their
        // family, and a family takes the place of its first variant among the other rows.
        private void Sort(Object parameter)
        {
            if (!(parameter is string key) || !_sortValues.ContainsKey(key))
                return;

            SortDescending = SortedBy == key && !SortDescending;
            SortedBy = key;

            foreach (AircraftRowViewModel family in _topRows.Where(r => r.IsFamily))
                family.SortVariants(CompareModels);

            _topRows.Sort((a, b) => CompareModels(a.Model ?? a.Variants[0].Model, b.Model ?? b.Variants[0].Model));

            FillAircraftRows();
        }

        // A click on a family heading folds it; a click on an aircraft shows its details
        private void SelectAircraftRow(Object parameter)
        {
            if (!(parameter is AircraftRowViewModel row))
                return;

            if (row.IsFamily)
                ToggleFamily(row);
            else
                AircraftDetailsViewModel.Show(AircraftDetails.ForNew(row.Model), "Add to basket", () => AddToBasket(row.Model));
        }

        private void AddToBasket(AircraftModel model)
        {
            GameData.Instance.UserData.Basket.AddNew(model, CabinLayout.CreateDefault(model), 1);
        }
    }
}
