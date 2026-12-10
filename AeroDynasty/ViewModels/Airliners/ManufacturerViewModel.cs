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

namespace AeroDynasty.ViewModels.Airliners
{
    public class ManufacturerViewModel : _BaseViewModel
    {
        // Private vars
        private Manufacturer _manufacturer;
        private ObservableCollection<AircraftCartItem> _shoppingCart;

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
        public ICommand OpenShoppingCartCommand { get; }

        // Constructor
        public ManufacturerViewModel(Manufacturer manufacturer)
        {
            Manufacturer = manufacturer;
            AircraftRows = new ObservableCollection<AircraftRowViewModel>(BuildAircraftRows(manufacturer));

            // Init shopping cart
            ShoppingCart = new ObservableCollection<AircraftCartItem>();

            // Bind commands to actions
            SelectAircraftRowCommand = new RelayCommand(SelectAircraftRow);
            OpenShoppingCartCommand = new RelayCommand(OpenShoppingCart);
        }

        // Private funcs

        // A family with two or more orderable aircraft gets a heading (unfolded to start with); a lone
        // aircraft, or one without a family, is a row of its own. Both sorted together by name.
        private static IEnumerable<AircraftRowViewModel> BuildAircraftRows(Manufacturer manufacturer)
        {
            DateTime date = GameState.Instance.CurrentDate;

            var groups = GameData.Instance.AircraftModels
                .Where(m => m.IsActive && m.Manufacturer == manufacturer)
                .GroupBy(m => string.IsNullOrWhiteSpace(m.Family) ? m.Name : m.Family);

            var headings = new List<AircraftRowViewModel>();

            foreach (var group in groups)
            {
                List<AircraftModel> models = group.OrderBy(m => m.StartDate).ThenBy(m => m.Name).ToList();

                headings.Add(models.Count > 1
                    ? new AircraftRowViewModel(group.Key, models, date)
                    : new AircraftRowViewModel(models[0], date, false));
            }

            foreach (AircraftRowViewModel row in headings.OrderBy(r => r.Name))
            {
                yield return row;

                foreach (AircraftRowViewModel variant in row.Variants)
                    yield return variant;
            }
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
