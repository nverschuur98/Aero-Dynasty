using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners.Popup
{
    public class ShoppingCartPopupViewModel : _BaseViewModel
    {
        // Private vars
        private ObservableCollection<AircraftCartItem> _shoppingCart;

        // Public vars
        public ObservableCollection<AircraftCartItem> ShoppingCart
        {
            get => _shoppingCart;
            set
            {
                _shoppingCart = value;
                OnPropertyChanged(nameof(ShoppingCart));
            }
        }

        public int ShoppingCartAircraftCount { get => ShoppingCart.Sum(a => a.Amount); }
        public Price ShoppingCartTotalPrice { get => ShoppingCart.Aggregate(new Price(0), (sum, item) => sum + item.TotalPrice); }

        public string TotalLabel => $"Total · {ShoppingCartAircraftCount} aircraft";
        public string TotalText => ShoppingCartTotalPrice.Currency.FormatWhole(ShoppingCartTotalPrice.Amount);

        /// <summary>The order button is only live when there is something to order and the cash covers it.</summary>
        public bool CanOrder => ShoppingCartAircraftCount > 0 && ShoppingCartTotalPrice <= GameData.Instance.UserData.Airline.CashBalance;

        /// <summary>What the footer says: the cash left after ordering, or how much is missing.</summary>
        public string CashSummary
        {
            get
            {
                Price left = GameData.Instance.UserData.Airline.CashBalance - ShoppingCartTotalPrice;

                return left.Amount >= 0
                    ? $"Cash after the order: {left.Currency.FormatWhole(left.Amount)}"
                    : $"Not enough cash: {left.Currency.FormatWhole(-left.Amount)} short";
            }
        }

        // Commands and Events
        public ICommand OrderCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand IncreaseCommand { get; }
        public ICommand DecreaseCommand { get; }
        public event Action OrderCartRequest;
        public event Action CancelCartRequest;
        public event Action CloseRequest;

        /// <summary>An amount changed - the page behind the popup shows the cart total too.</summary>
        public event Action CartChanged;

        // Constructor
        public ShoppingCartPopupViewModel(ObservableCollection<AircraftCartItem> shoppingCart)
        {
            ShoppingCart = shoppingCart;

            // Bind commands to actions
            OrderCommand = new RelayCommand(Order);
            CancelCommand = new RelayCommand(Cancel);
            IncreaseCommand = new RelayCommand(p => ChangeAmount(p as AircraftCartItem, 1));
            DecreaseCommand = new RelayCommand(p => ChangeAmount(p as AircraftCartItem, -1));
        }

        // Private funcs

        private void ChangeAmount(AircraftCartItem item, int step)
        {
            // Stops at one: "Empty cart" is how an order is dropped.
            if (item == null || item.Amount + step < 1)
                return;

            item.Amount += step;

            OnPropertyChanged(nameof(ShoppingCartTotalPrice));
            OnPropertyChanged(nameof(TotalLabel));
            OnPropertyChanged(nameof(TotalText));
            OnPropertyChanged(nameof(CashSummary));
            OnPropertyChanged(nameof(CanOrder));
            CartChanged?.Invoke();
        }

        // Public funcs

        // Command handling
        private void Order()
        {
            OrderCartRequest?.Invoke();
            CloseRequest?.Invoke();
        }

        private void Cancel()
        {
            //Empty Cart
            CancelCartRequest?.Invoke();
            CloseRequest?.Invoke();
        }
    }
}
