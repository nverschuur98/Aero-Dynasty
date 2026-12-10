using System;
using System.Collections.Generic;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management.Popup
{
    /// <summary>One route in the routes popup, and the level it flies with.</summary>
    public class ServiceRouteRowViewModel : _BaseViewModel
    {
        private readonly IServiceLevelService _serviceLevels;
        private readonly Route _route;
        private readonly Action _moved;

        public string Names => Place(_route.Origin) + " to " + Place(_route.Destination);
        public string Code => _route.Origin.ICAO + "-" + _route.Destination.ICAO;

        public IReadOnlyList<ServiceLevel> Levels => _route.Owner.ServiceLevels;

        public ServiceLevel Level
        {
            get => _route.ServiceLevel;
            set
            {
                // The dropdown reports null while its text is being cleared: that is not a choice
                bool isMove = value != null && value.Id != _route.ServiceLevelId
                    && _serviceLevels.Assign(_route, value).Success;

                OnPropertyChanged(nameof(Level));

                if (isMove)
                    _moved();
            }
        }

        public ServiceRouteRowViewModel(IServiceLevelService serviceLevels, Route route, Action moved)
        {
            _serviceLevels = serviceLevels;
            _route = route;
            _moved = moved;
        }

        private static string Place(Airport airport)
        {
            return string.IsNullOrWhiteSpace(airport.Town) ? airport.Name : airport.Town;
        }
    }
}
