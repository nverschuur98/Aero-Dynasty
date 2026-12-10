using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management.Popup
{
    /// <summary>
    /// The routes of one service level, each with a dropdown to move it to another. A move is stored at
    /// once. The list is taken when the popup opens, so a moved route stays on it until the popup closes.
    /// Clicking a route opens its page; with unsaved edits on the Service page the popup asks first.
    /// </summary>
    public class ServiceRoutesPopupViewModel : _BaseViewModel
    {
        public IReadOnlyList<ServiceRouteRowViewModel> Rows { get; }

        /// <summary>True while asking whether to leave the page and drop its edits; the list is hidden then.</summary>
        public bool IsConfirming => _pending != null;
        public bool IsListing => _pending == null;

        public ICommand CloseCommand { get; }
        public ICommand OpenRouteCommand { get; }
        public ICommand LeaveCommand { get; }
        public ICommand StayCommand { get; }

        private Route _pending;

        /// <param name="moved">Invoked after each move.</param>
        /// <param name="hasUnsavedChanges">Whether leaving the page would drop edits.</param>
        /// <param name="openRoute">Opens a route's page, once the popup has closed.</param>
        public ServiceRoutesPopupViewModel(IServiceLevelService serviceLevels, Airline airline, ServiceLevel level, Action moved,
            Func<bool> hasUnsavedChanges, Action<Route> openRoute)
        {
            Rows = serviceLevels.GetRoutes(airline, level)
                .Select(r => new ServiceRouteRowViewModel(serviceLevels, r, moved))
                .OrderBy(r => r.Names)
                .ToList();

            CloseCommand = new RelayCommand(() => ModalService.Instance.Close());

            Action<Route> leave = route =>
            {
                ModalService.Instance.Close();
                openRoute(route);
            };

            OpenRouteCommand = new RelayCommand(parameter =>
            {
                Route route = ((ServiceRouteRowViewModel)parameter).Route;

                if (hasUnsavedChanges())
                    SetPending(route);
                else
                    leave(route);
            });
            LeaveCommand = new RelayCommand(() => leave(_pending));
            StayCommand = new RelayCommand(() => SetPending(null));
        }

        private void SetPending(Route route)
        {
            _pending = route;
            OnPropertyChanged(nameof(IsConfirming));
            OnPropertyChanged(nameof(IsListing));
        }
    }
}
