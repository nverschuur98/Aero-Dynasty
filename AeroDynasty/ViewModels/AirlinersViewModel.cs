using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Airliners;

namespace AeroDynasty.ViewModels
{
    public class AirlinersViewModel : _BaseViewModel
    {
        // Private vars
        private _BaseViewModel _currentDetailContent;

        // Public vars 
        public _BaseViewModel CurrentDetailContent
        {
            get => _currentDetailContent;
            set
            {
                _currentDetailContent = value;
                OnPropertyChanged(nameof(CurrentDetailContent));
                OnPropertyChanged(nameof(IsFleetActive));
                OnPropertyChanged(nameof(IsManufacturersActive));
                OnPropertyChanged(nameof(SidebarManufacturer));
                OnPropertyChanged(nameof(ShowBasket));
                OnPropertyChanged(nameof(IsUsedMarketActive));
            }
        }

        // The sidebar under the menu: who is being bought from, and the basket on the buying pages.
        public Manufacturer SidebarManufacturer => (_currentDetailContent as ManufacturerViewModel)?.Manufacturer;
        // Only with something in it, or something to say (a used airliner that dropped out of it)
        public bool ShowBasket => (IsManufacturersActive || IsUsedMarketActive)
            && (BasketCard.Basket.Count > 0 || BasketCard.Basket.Notice != null);
        public BasketCardViewModel BasketCard { get; } = new BasketCardViewModel();

        // Sidebar highlight - "Manufacturers" stays lit while viewing one manufacturer's catalog too.
        public bool IsUsedMarketActive => _currentDetailContent is UsedMarketViewModel;
        public bool IsFleetActive => _currentDetailContent is FleetViewModel;
        public bool IsManufacturersActive => _currentDetailContent is ManufacturersViewModel || _currentDetailContent is ManufacturerViewModel;

        // Commands
        public ICommand NavigateFleetCommand { get; }
        public ICommand NavigateManufacturersCommand { get; }

        public ICommand NavigateUsedMarketCommand { get; }

        // Constructor
        public AirlinersViewModel()
        {
            // Bind commands
            NavigateFleetCommand = new RelayCommand(NavigateFleet);
            NavigateUsedMarketCommand = new RelayCommand(() => CurrentDetailContent = new UsedMarketViewModel());
            NavigateManufacturersCommand = new RelayCommand(NavigateManufacturers);

            // Weakly, as the basket outlives this screen. An empty name means every property.
            PropertyChangedEventManager.AddHandler(BasketCard.Basket, OnBasketChanged, string.Empty);
        }

        // Private funcs
        private void OnBasketChanged(object sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(ShowBasket));


        // Public funcs

        // Command and event handling
        private void NavigateFleet()
        {
            var content = new FleetViewModel();
            CurrentDetailContent = content;
        }

        private void NavigateManufacturers()
        {
            var content = new ManufacturersViewModel();
            content.ManufacturerOpenRequest += OpenManufacturer;
            CurrentDetailContent = content;
        }

        private void OpenManufacturer(Manufacturer manufacturer)
        {
            //Open the manufacturer view
            CurrentDetailContent = new ManufacturerViewModel(manufacturer);
        }
    }
}
