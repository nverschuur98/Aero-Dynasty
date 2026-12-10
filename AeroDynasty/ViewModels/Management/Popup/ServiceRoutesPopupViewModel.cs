using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management.Popup
{
    /// <summary>
    /// The routes of one service level, each with a dropdown to move it to another. A move is stored at
    /// once. The list is taken when the popup opens, so a moved route stays on it until the popup closes.
    /// </summary>
    public class ServiceRoutesPopupViewModel : _BaseViewModel
    {
        public IReadOnlyList<ServiceRouteRowViewModel> Rows { get; }

        public ICommand CloseCommand { get; }

        /// <param name="moved">Invoked after each move.</param>
        public ServiceRoutesPopupViewModel(IServiceLevelService serviceLevels, Airline airline, ServiceLevel level, Action moved)
        {
            Rows = serviceLevels.GetRoutes(airline, level)
                .Select(r => new ServiceRouteRowViewModel(serviceLevels, r, moved))
                .OrderBy(r => r.Names)
                .ToList();

            CloseCommand = new RelayCommand(() => ModalService.Instance.Close());
        }
    }
}
