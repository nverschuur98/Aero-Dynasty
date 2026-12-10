using System;
using System.Collections.Generic;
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
        private string _orderProblem;

        // Public vars
        public AircraftBasket ShoppingCart { get; }

        // The totals block
        public string AircraftLabel => $"Aircraft ({ShoppingCart.AircraftCount})";
        public string AircraftText => Money(ShoppingCart.Aggregate(new Price(0), (sum, l) => sum + l.UnitPrice * l.Amount));
        public string FitOutText => Money(ShoppingCart.Aggregate(new Price(0), (sum, l) => sum + l.FitOutPrice * l.Amount));
        public string TotalText => Money(ShoppingCart.Total);
        public string CashAfterText => Money(_buyer.CashBalance - ShoppingCart.Total);

        /// <summary>The order button is only live when there is something to order and the cash covers it.</summary>
        public bool CanOrder => ShoppingCart.AircraftCount > 0 && ShoppingCart.Total <= _buyer.CashBalance;

        /// <summary>How much is missing to place the order; null when the cash covers it.</summary>
        public string Shortfall => ShoppingCart.Total <= _buyer.CashBalance
            ? null
            : $"Not enough cash: {Money(ShoppingCart.Total - _buyer.CashBalance)} short.";

        /// <summary>Why the order was refused; null until it is.</summary>
        public string OrderProblem
        {
            get => _orderProblem;
            private set { _orderProblem = value; OnPropertyChanged(nameof(OrderProblem)); }
        }

        // Commands and Events
        public ICommand OrderCommand { get; }
        public ICommand CloseCommand { get; }
        public ICommand RemoveCommand { get; }
        public ICommand ConfigureCommand { get; }
        public ICommand IncreaseCommand { get; }
        public ICommand DecreaseCommand { get; }
        /// <summary>The order went through: the cart is to be emptied.</summary>
        public event Action OrderPlaced;
        public event Action CloseRequest;

        // Constructor
        public ShoppingCartPopupViewModel(AircraftBasket shoppingCart)
        {
            ShoppingCart = shoppingCart;

            // The game keeps running behind the popup, so the cash can change while it is open. A weak
            // subscription, because the airline outlives every popup.
            PropertyChangedEventManager.AddHandler(_buyer, OnCashChanged, nameof(Airline.CashBalance));

            // A used airliner can be sold to someone else while the popup is open
            PropertyChangedEventManager.AddHandler(shoppingCart, (s, e) =>
            {
                OnPropertyChanged(nameof(AircraftLabel));
                OnPropertyChanged(nameof(AircraftText));
                OnPropertyChanged(nameof(FitOutText));
                OnPropertyChanged(nameof(TotalText));
                RaiseAffordability();
            }, nameof(AircraftBasket.Total));

            // Bind commands to actions
            OrderCommand = new RelayCommand(Order);
            CloseCommand = new RelayCommand(() => CloseRequest?.Invoke());
            RemoveCommand = new RelayCommand(p =>
            {
                if (p is AircraftOrderLine line)
                {
                    ShoppingCart.Remove(line);
                    OrderProblem = null;
                }
            });
            ConfigureCommand = new RelayCommand(p =>
            {
                if (p is AircraftOrderLine line && line.CanConfigure)
                    CabinConfiguratorViewModel.Edit(line, Show);
            });
            IncreaseCommand = new RelayCommand(p => ChangeAmount(p as AircraftOrderLine, 1));
            DecreaseCommand = new RelayCommand(p => ChangeAmount(p as AircraftOrderLine, -1));
        }

        // Public funcs

        /// <summary>Opens the popup on the game's basket.</summary>
        public static void Show()
        {
            AircraftBasket basket = GameData.Instance.UserData.Basket;

            var popup = new ShoppingCartPopupViewModel(basket);
            popup.OrderPlaced += basket.Clear;
            popup.CloseRequest += ModalService.Instance.Close;
            ModalService.Instance.Show("Your basket", popup, true);
        }

        // Private funcs

        private void ChangeAmount(AircraftOrderLine item, int step)
        {
            // Stops at one: the bin is how a line is dropped.
            if (item == null || item.Amount + step < 1)
                return;

            item.Amount += step;
            OrderProblem = null;
        }

        private void RaiseAffordability()
        {
            OnPropertyChanged(nameof(CashAfterText));
            OnPropertyChanged(nameof(Shortfall));
            OnPropertyChanged(nameof(CanOrder));
        }

        private static string Money(Price price) => price.Currency.FormatWhole(price.Amount);

        // Event handling
        private void OnCashChanged(object sender, PropertyChangedEventArgs e)
        {
            RaiseAffordability();
        }

        // Public funcs

        // Command handling
        private void Order()
        {
            // Used lines are bought from the used market, new ones from the fleet service
            OperationResult<IReadOnlyList<Airliner>> result =
                new UsedMarketService().PlaceOrder(_buyer, ShoppingCart.ToList(), _fleetService);

            // Refused: nothing was bought, so the cart and the popup stay as they are.
            if (!result.Success)
            {
                OrderProblem = result.Reason;
                return;
            }

            OrderPlaced?.Invoke();
            CloseRequest?.Invoke();
        }
    }
}
