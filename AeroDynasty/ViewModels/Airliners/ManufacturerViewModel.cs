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
using System.Collections.ObjectModel;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;

namespace AeroDynasty.ViewModels.Airliners
{
    public class ManufacturerViewModel : _BaseViewModel
    {
        // Private vars
        private Manufacturer _manufacturer;
        private ObservableCollection<AircraftCartItem> _shoppingCart;
        // The top level of the table (family headings and lone aircraft), in the order they are shown
        private readonly List<AircraftRowViewModel> _topRows;
        private string _sortedBy;
        private bool _sortDescending;

        // What each sortable column sorts on, by the column's sort key. Null means the aircraft has no
        // such figure (a freighter has no seats), which goes to the bottom whichever way it is sorted.
        private static readonly Dictionary<string, Func<AircraftModel, IComparable>> _sortValues =
            new Dictionary<string, Func<AircraftModel, IComparable>>
            {
                { "Name", m => m.Name },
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
        public ObservableCollection<AircraftCartItem> ShoppingCart
        {
            get => _shoppingCart;
            private set
            {
                _shoppingCart = value;
                OnPropertyChanged(nameof(ShoppingCart));
                OnPropertyChanged(nameof(ShoppingCartTotalPrice));
            }
        }
        public Price ShoppingCartTotalPrice { get { return new Price(ShoppingCart.Sum(i => i.TotalPrice.Amount)); } }

        // Commands
        public ICommand SelectAircraftRowCommand { get; }
        public ICommand SortCommand { get; }
        public ICommand OpenShoppingCartCommand { get; }

        // Constructor
        public ManufacturerViewModel(Manufacturer manufacturer)
        {
            Manufacturer = manufacturer;
            _topRows = BuildTopRows(manufacturer);
            AircraftRows = new ObservableCollection<AircraftRowViewModel>();
            FillAircraftRows();

            // Init shopping cart
            ShoppingCart = new ObservableCollection<AircraftCartItem>();

            // Bind commands to actions
            SelectAircraftRowCommand = new RelayCommand(SelectAircraftRow);
            SortCommand = new RelayCommand(Sort);
            OpenShoppingCartCommand = new RelayCommand(OpenShoppingCart);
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

        private void FillAircraftRows()
        {
            AircraftRows.Clear();

            foreach (AircraftRowViewModel row in _topRows)
            {
                AircraftRows.Add(row);

                if (!row.IsExpanded)
                    continue;

                foreach (AircraftRowViewModel variant in row.Variants)
                    AircraftRows.Add(variant);
            }
        }

        private int CompareModels(AircraftModel a, AircraftModel b)
        {
            IComparable valueA = _sortValues[SortedBy](a);
            IComparable valueB = _sortValues[SortedBy](b);
            int result = 0;

            if (valueA == null || valueB == null)
            {
                // Missing figures last, whatever the direction
                result = (valueA == null).CompareTo(valueB == null);
            }
            else
            {
                result = valueA.CompareTo(valueB);
                if (SortDescending)
                    result = -result;
            }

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
                foreach (AircraftRowViewModel variant in family.Variants)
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

        // A click on a family heading folds it; a click on an aircraft offers to buy it
        private void SelectAircraftRow(Object parameter)
        {
            if (!(parameter is AircraftRowViewModel row))
                return;

            if (row.IsFamily)
                ToggleFamily(row);
            else
                OpenAddAircraftToCart(row.Model);
        }

        private void OpenAddAircraftToCart(AircraftModel aircraftModel)
        {
            var popupContent = new AddAircraftToCartPopupViewModel(aircraftModel);
            popupContent.AddCartItemRequest += AddCartItem;
            popupContent.CloseRequest += ModalService.Instance.Close;
            ModalService.Instance.Show("Add aircraft to cart", popupContent);
        }

        private void OpenShoppingCart()
        {
            var popupContent = new ShoppingCartPopupViewModel(_shoppingCart);
            popupContent.OrderPlaced += CancelCart;
            popupContent.CancelCartRequest += CancelCart;
            popupContent.CloseRequest += ModalService.Instance.Close;
            popupContent.CartChanged += () => OnPropertyChanged(nameof(ShoppingCartTotalPrice));
            ModalService.Instance.Show("Shopping Cart", popupContent);
        }

        // Event Handling
        private void AddCartItem(AircraftCartItem item)
        {
            ShoppingCart.Add(item);
            OnPropertyChanged(nameof(ShoppingCartTotalPrice));
        }

        private void CancelCart()
        {
            ShoppingCart.Clear();
            OnPropertyChanged(nameof(ShoppingCartTotalPrice));
        }
    }
}
