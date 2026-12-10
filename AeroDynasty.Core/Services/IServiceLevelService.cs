using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// An airline's service levels and which routes use them. Same contract as <see cref="IRouteService"/>:
    /// a Check changes nothing and returns a readable problem or null, the action does everything or
    /// nothing, and it is called from the UI thread only.
    /// </summary>
    public interface IServiceLevelService
    {
        /// <summary>The name is filled in and no other level of this airline has it.</summary>
        string CheckCreate(Airline airline, string name);

        /// <summary>Adds a level with <paramref name="copyFrom"/>'s settings.</summary>
        OperationResult<ServiceLevel> Create(Airline airline, string name, ServiceLevel copyFrom);

        /// <summary>Every name filled in and unique, once <paramref name="edited"/> has replaced its originals.</summary>
        string CheckSave(Airline airline, IReadOnlyList<ServiceLevel> edited);

        /// <summary>Replaces the airline's levels that share an id with one in <paramref name="edited"/>.</summary>
        OperationResult Save(Airline airline, IReadOnlyList<ServiceLevel> edited);

        /// <summary>Standard cannot be deleted, and the routes need another level to go to.</summary>
        string CheckDelete(Airline airline, ServiceLevel level, ServiceLevel moveTo);

        OperationResult Delete(Airline airline, ServiceLevel level, ServiceLevel moveTo);

        OperationResult Assign(Route route, ServiceLevel level);

        IReadOnlyList<Route> GetRoutes(Airline airline, ServiceLevel level);

        /// <summary>Cabin crew aboard this model. A type that carries none (cargo) stays at none.</summary>
        int GetCrew(ServiceLevel level, AircraftModel model);

        /// <summary>Passenger appeal of one cabin in stars, 1 to 5. Standard is 3.</summary>
        double GetAppeal(ServiceLevel level, CabinClass cabinClass);

        /// <summary>
        /// The one figure for a whole level: the appeal of the cabins the airline has unlocked, each
        /// weighted by the share of demand that wants it.
        /// </summary>
        double GetAverageAppeal(Airline airline, ServiceLevel level);

        /// <summary>
        /// Estimate of today's cabin crew cost per seat and flight hour, averaged over the airline's
        /// fleet. Null when it has no airliner with seats.
        /// </summary>
        Price GetCrewCostPerPassengerHour(Airline airline, ServiceLevel level);

        /// <summary>
        /// Estimate of today's catering cost per passenger on one flight, over the same cabins and
        /// weights as <see cref="GetAverageAppeal"/>.
        /// </summary>
        Price GetCateringCostPerPassenger(Airline airline, ServiceLevel level);
    }
}
