using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners.Popup
{
    public class ShoppingCartPopupViewModel : _BaseViewModel
    {
        // Private vars
        private readonly IFleetService _fleetService = new FleetService();
        private readonly Airline _buyer = GameData.Instance.UserData.Airline;
        private ObservableCollection<AircraftCartItem> _shoppingCart;
        private string _orderProblem;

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
        public bool CanOrder => ShoppingCartAircraftCount > 0 && ShoppingCartTotalPrice <= _buyer.CashBalance;

        /// <summary>What the footer says: the cash left after ordering, or how much is missing.</summary>
        public string CashSummary
        {
            get
            {
                Price left = _buyer.CashBalance - ShoppingCartTotalPrice;

                return left.Amount >= 0
                    ? $"Cash after the order: {left.Currency.FormatWhole(left.Amount)}"
                    : $"Not enough cash: {left.Currency.FormatWhole(-left.Amount)} short";
            }
        }

        /// <summary>Why the order was refused; null until it is.</summary>
        public string OrderProblem
        {
            get => _orderProblem;
            private set { _orderProblem = value; OnPropertyChanged(nameof(OrderProblem)); }
        }

        // Commands and Events
        public ICommand OrderCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand IncreaseCommand { get; }
        public ICommand DecreaseCommand { get; }
        /// <summary>The order went through: the cart is to be emptied.</summary>
        public event Action OrderPlaced;
        public event Action CancelCartRequest;
        public event Action CloseRequest;

        /// <summary>An amount changed - the page behind the popup shows the cart total too.</summary>
        public event Action CartChanged;

        // Constructor
        public ShoppingCartPopupViewModel(ObservableCollection<AircraftCartItem> shoppingCart)
        {
            ShoppingCart = shoppingCart;

            // The game keeps running behind the popup, so the cash can change while it is open. A weak
            // subscription, because the airline outlives every popup.
            PropertyChangedEventManager.AddHandler(_buyer, OnCashChanged, nameof(Airline.CashBalance));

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
            OrderProblem = null;

            OnPropertyChanged(nameof(ShoppingCartTotalPrice));
            OnPropertyChanged(nameof(TotalLabel));
            OnPropertyChanged(nameof(TotalText));
            RaiseAffordability();
            CartChanged?.Invoke();
        }

        private void RaiseAffordability()
        {
            OnPropertyChanged(nameof(CashSummary));
            OnPropertyChanged(nameof(CanOrder));
        }

        // Event handling
        private void OnCashChanged(object sender, PropertyChangedEventArgs e)
        {
            RaiseAffordability();
        }

        // Public funcs

        // Command handling
        private void Order()
        {
            OperationResult<IReadOnlyList<Airliner>> result = _fleetService.Purchase(_buyer,
                ShoppingCart.Select(item => (item.AircraftModel, item.Amount)).ToList());

            // Refused: nothing was bought, so the cart and the popup stay as they are.
            if (!result.Success)
            {
                OrderProblem = result.Reason;
                return;
            }

            OrderPlaced?.Invoke();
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
