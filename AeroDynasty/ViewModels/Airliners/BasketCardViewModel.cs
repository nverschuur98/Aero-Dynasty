using System.Windows.Input;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Airliners.Popup;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>The basket card in the Airliners sidebar: what is in the order, and the way into it.</summary>
    public class BasketCardViewModel : _BaseViewModel
    {
        // Public vars

        /// <summary>The game's one basket. It raises its own totals, so the card binds to it directly.</summary>
        public AircraftBasket Basket => GameData.Instance.UserData.Basket;

        // Commands
        public ICommand ViewCommand { get; }
        public ICommand EmptyCommand { get; }

        // Constructor
        public BasketCardViewModel()
        {
            ViewCommand = new RelayCommand(View);
            EmptyCommand = new RelayCommand(Empty);
        }

        // Command handling
        private void View()
        {
            ShoppingCartPopupViewModel.Show();
        }

        private void Empty()
        {
            Basket.Clear();
        }
    }
}
