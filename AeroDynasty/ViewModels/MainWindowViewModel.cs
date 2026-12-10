using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels
{
    public class MainWindowViewModel : _BaseViewModel
    {
        //Private Vars
        private _BaseViewModel _currentContent;
        private UserData _userData;

        //Public Vars
        public _BaseViewModel CurrentContent
        {
            get => _currentContent;
            set
            {
                _currentContent = value;
                OnPropertyChanged(nameof(CurrentContent));
                RaiseSectionActive();
            }
        }

        // One bool per top-nav button (see MainWindow.xaml) - highlights whichever section is showing.
        public bool IsHomeActive => _currentContent is HomeViewModel;
        public bool IsRoutesActive => _currentContent is RoutesViewModel;
        public bool IsAirportsActive => _currentContent is AirportsViewModel;
        public bool IsAirlinersActive => _currentContent is AirlinersViewModel;
        public bool IsAirlinesActive => _currentContent is AirlinesViewModel;
        public bool IsManagementActive => _currentContent is ManagementViewModel;
        public bool IsSettingsActive => _currentContent is SettingsViewModel;

        private void RaiseSectionActive()
        {
            OnPropertyChanged(nameof(IsHomeActive));
            OnPropertyChanged(nameof(IsRoutesActive));
            OnPropertyChanged(nameof(IsAirportsActive));
            OnPropertyChanged(nameof(IsAirlinersActive));
            OnPropertyChanged(nameof(IsAirlinesActive));
            OnPropertyChanged(nameof(IsManagementActive));
            OnPropertyChanged(nameof(IsSettingsActive));
        }

        public string FormattedCurrentDate{ get => GameState.Instance.FormattedCurrentDate; }
        public string CurrentDayOfWeek { get => GameState.Instance.CurrentDate.DayOfWeek.ToString(); }
        public Price CurrentFuelPrice { get => GameData.Instance.GlobalModifiers.CurrentFuelPrice; }
        // The price keeps four decimals for the simulation; the player sees cents
        public string FuelPriceText { get => CurrentFuelPrice.Currency.Format(CurrentFuelPrice.Amount); }
        public UserData UserData
        {
            get => _userData;
            set
            {
                if (_userData == value)
                    return;

                if (_userData != null)
                {
                    _userData.PropertyChanged -= UserData_PropertyChanged; // Unsubscribe from old instance
                    if (_userData.Airline != null)
                        _userData.Airline.CashBalance.PropertyChanged -= CashBalance_PropertyChanged;
                }

                _userData = value;
                OnPropertyChanged(nameof(UserData));
                OnPropertyChanged(nameof(GameIsLoaded));

                if (_userData != null)
                {
                    _userData.PropertyChanged += UserData_PropertyChanged; // Subscribe to new instance
                    if(_userData.Airline != null)
                        _userData.Airline.CashBalance.PropertyChanged += CashBalance_PropertyChanged;
                }
            }
        }
        public bool GameIsLoaded { get
            {
                return UserData.Airline == null ? false : true;
            } 
        }

        //Commands
        public ICommand NavigateHomeCommand { get; }
        public ICommand NavigateRoutesCommand { get; }
        public ICommand NavigateAirportsCommand { get; }
        public ICommand NavigateAirlinersCommand { get; }
        public ICommand NavigateAirlinesCommand { get; }
        public ICommand NavigateManagementCommand { get; }
        public ICommand NavigateSettingsCommand { get; }
        public ICommand SetSpeedCommand { get; }
        public ICommand PauseCommand { get; }

        /// <summary>Current game speed (1/2/4/8) - used by the speed buttons to highlight whichever is active.</summary>
        public int GameSpeed => GameState.Instance.GameSpeed;
        public bool IsPaused => GameState.Instance.IsPaused;

        // One bool per speed button (see MainWindow.xaml) - only "active" (highlighted) while actually
        // playing at that speed, not while paused at whatever speed it'll resume at.
        public bool IsSpeed1Active => !IsPaused && GameSpeed == 1;
        public bool IsSpeed2Active => !IsPaused && GameSpeed == 2;
        public bool IsSpeed4Active => !IsPaused && GameSpeed == 4;
        public bool IsSpeed8Active => !IsPaused && GameSpeed == 8;

        public MainWindowViewModel()
        {
            UserData = GameData.Instance.UserData; // This will trigger the setter logic

            // Subscribe to PropertyChanged event of GameData
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;

            //Bind commands to actions
            NavigateHomeCommand = new RelayCommand(NavigateHome);
            NavigateRoutesCommand = new RelayCommand(NavigateRoutes);
            NavigateAirportsCommand = new RelayCommand(NavigateAirports);
            NavigateAirlinersCommand = new RelayCommand(NavigateAirliners);
            NavigateAirlinesCommand = new RelayCommand(NavigateAirlines);
            NavigateManagementCommand = new RelayCommand(NavigateManagement);
            NavigateSettingsCommand = new RelayCommand(NavigateSettings);
            SetSpeedCommand = new RelayCommand(parameter => SetSpeed(Convert.ToInt32(parameter)));
            PauseCommand = new RelayCommand(Pause);
        }

        //Command Handling
        private void NavigateHome()
        {
            CurrentContent = new HomeViewModel();
        }

        private void NavigateRoutes()
        {
            var content = new RoutesViewModel();
            content.AirportOpenRequest += NavigateToAirport;
            CurrentContent = content;
        }
        private void NavigateAirports()
        {
            var content = new AirportsViewModel();
            content.ShowMap();
            CurrentContent = content;
        }

        /// <summary>
        /// Cross-section navigation: switches to the Airports section already showing a specific
        /// airport's detail page, e.g. in response to an airport marker being clicked on a map
        /// hosted by a different section (only MainWindowViewModel can switch top-level sections).
        /// </summary>
        private void NavigateToAirport(Airport airport)
        {
            var content = new AirportsViewModel();
            content.ShowAirport(airport);
            CurrentContent = content;
        }

        /// <summary>
        /// Cross-section navigation: the Routes section already showing one route's page, e.g. from the
        /// routes of a service level under Management.
        /// </summary>
        private void NavigateToRoute(Route route)
        {
            var content = new RoutesViewModel();
            content.AirportOpenRequest += NavigateToAirport;
            content.ShowRoute(route);
            CurrentContent = content;
        }

        private void NavigateAirliners()
        {
            CurrentContent = new AirlinersViewModel();
        }
        private void NavigateAirlines()
        {
            CurrentContent = new AirlinesViewModel();
        }

        private void NavigateManagement()
        {
            var content = new ManagementViewModel();
            content.ShowFinance();
            content.RouteOpenRequest += NavigateToRoute;
            CurrentContent = content;
        }

        private void NavigateSettings()
        {
            CurrentContent = new SettingsViewModel();
        }

        private void SetSpeed(int speed)
        {
            GameState.Instance.SetSpeedCommand.Execute(speed);
        }

        private void Pause()
        {
            GameState.Instance.PauseCommand.Execute(null);
        }

        private void CashBalance_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Price.Amount))
            {
                OnPropertyChanged(nameof(UserData.Airline.CashBalance));
            }
        }

        private void UserData_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(UserData.Airline))
            {
                OnPropertyChanged(nameof(GameIsLoaded)); // Refresh UI when Airline changes
            }
        }

        // Event handler for when properties change in GameState
        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GameState.CurrentDate))
            {
                OnPropertyChanged(nameof(FormattedCurrentDate)); // Notify that FormattedCurrentDate has changed
                OnPropertyChanged(nameof(CurrentDayOfWeek));
                OnPropertyChanged(nameof(FuelPriceText)); // We know this changes daily, so we can request an update daily
            }
            else if (e.PropertyName == nameof(GameState.GameSpeed) || e.PropertyName == nameof(GameState.IsPaused))
            {
                OnPropertyChanged(nameof(GameSpeed));
                OnPropertyChanged(nameof(IsPaused));
                OnPropertyChanged(nameof(IsSpeed1Active));
                OnPropertyChanged(nameof(IsSpeed2Active));
                OnPropertyChanged(nameof(IsSpeed4Active));
                OnPropertyChanged(nameof(IsSpeed8Active));
            }
        }

    }
}
