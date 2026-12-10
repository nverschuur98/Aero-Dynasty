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
        private ICollectionView _aircraftModels;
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
        public ICollectionView AircraftModels
        {
            get => _aircraftModels;
            set
            {
                _aircraftModels = value;
                OnPropertyChanged(nameof(AircraftModels));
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
        public ICommand OpenAddAircraftToCartCommand { get; }
        public ICommand OpenShoppingCartCommand { get; }

        // Constructor
        public ManufacturerViewModel(Manufacturer manufacturer)
        {
            Manufacturer = manufacturer;
            AircraftModels = AircraftModel.GetAircraftModels(m => m.Manufacturer == manufacturer);

            // Set sorting to aircraft models
            AircraftModels.SortDescriptions.Add(new SortDescription(nameof(AircraftModel.Name), ListSortDirection.Ascending));

            // Init shopping cart
            ShoppingCart = new ObservableCollection<AircraftCartItem>();

            // Bind commands to actions
            OpenAddAircraftToCartCommand = new RelayCommand(OpenAddAircraftToCart);
            OpenShoppingCartCommand = new RelayCommand(OpenShoppingCart);
        }

        // Private funcs
        
        // Public funcs

        // Command handling
        private void OpenAddAircraftToCart(Object parameter)
        {
            if(parameter is AircraftModel aircraftModel)
            {
                var popupContent = new AddAircraftToCartPopupViewModel(aircraftModel);
                popupContent.AddCartItemRequest += AddCartItem;
                popupContent.CloseRequest += ModalService.Instance.Close;
                ModalService.Instance.Show("Add aircraft to cart", popupContent);
            }
        }

        private void OpenShoppingCart()
        {
            var popupContent = new ShoppingCartPopupViewModel(_shoppingCart);
            popupContent.OrderCartRequest += OrderCart;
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

        private void OrderCart()
        {
            // Check if the airline has sufficient money
            if(ShoppingCartTotalPrice <= GameData.Instance.UserData.Airline.CashBalance)
            {
                foreach(AircraftCartItem row in ShoppingCart)
                {
                    row.BuyAircraftsCommand.Execute(null);
                }

                // TODO: Handle if not sufficient money
            }

            CancelCart();
        }

        private void CancelCart()
        {
            ShoppingCart.Clear();
            OnPropertyChanged(nameof(ShoppingCartTotalPrice));
        }
    }
}
