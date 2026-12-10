using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Routes;

namespace AeroDynasty.ViewModels
{
    public class RoutesViewModel : _BaseViewModel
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
                OnPropertyChanged(nameof(IsRoutesListActive));
                OnPropertyChanged(nameof(IsNewRouteActive));
            }
        }

        // Sidebar highlight - "Routes" stays lit while viewing a single route's detail too.
        public bool IsRoutesListActive => _currentDetailContent is Routes.RoutesViewModel || _currentDetailContent is Routes.RouteViewModel;
        public bool IsNewRouteActive => _currentDetailContent is CreateRouteViewModel;

        // Commands
        public ICommand NavigateRoutesCommand { get; }
        public ICommand NavigateNewRouteCommand { get; }

        // Bubbled up from the Routes list page so MainWindowViewModel (the only place that can
        // switch between top-level sections) can navigate to the Airports section for a specific
        // airport clicked on the route map.
        public event Action<Airport> AirportOpenRequest;

        // Constructor
        public RoutesViewModel()
        {

            // Bind commands
            NavigateRoutesCommand = new RelayCommand(NavigateRoutes);
            NavigateNewRouteCommand = new RelayCommand(NavigateNewRoute);
        }

        // Private funcs
        private void closeCurrentDetailContent()
        {
            CurrentDetailContent = null;
        }

        // Public funcs

        /// <summary>Opens this section on one route's page, for a link from another section.</summary>
        public void ShowRoute(Route route) => NavigateRoute(route);

        // Command and event handling
        private void NavigateRoutes()
        {
            var content = new Routes.RoutesViewModel();
            content.RouteOpenRequest += NavigateRoute;
            content.NewRouteRequest += NavigateNewRoute;
            content.AirportOpenRequest += airport => AirportOpenRequest?.Invoke(airport);
            CurrentDetailContent = content;
        }

        private void NavigateRoute(Route route)
        {
            var content = new Routes.RouteViewModel(route);
            content.CloseRequest += closeCurrentDetailContent;
            content.AirportOpenRequest += airport => AirportOpenRequest?.Invoke(airport);
            CurrentDetailContent = content;
        }

        private void NavigateNewRoute()
        {
            var content = new CreateRouteViewModel();

            // Cancelling goes back to the routes list; creating opens the new route, and - when asked -
            // straight into its round-trip planner (the route starts empty, so that is the natural next step).
            content.CloseRequest += NavigateRoutes;
            content.RouteCreated += (route, planRoundTrips) =>
            {
                NavigateRoute(route);

                if (planRoundTrips && CurrentDetailContent is Routes.RouteViewModel routePage)
                    routePage.OpenScheduleCommand.Execute(null);
            };

            CurrentDetailContent = content;
        }

    }
}
