using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// Fitting a cabin: what an airline can choose today, how much room and money it takes, and whether it
    /// fits the airframe. Same contract as <see cref="IRouteService"/>: a Check changes nothing and
    /// returns a readable problem or null.
    /// </summary>
    public interface ICabinService
    {
        /// <summary>The seat types of a class the airline can fit today, the standard seat first.</summary>
        IReadOnlyList<SeatType> GetSeatTypes(Airline airline, CabinClass cabinClass);

        /// <summary>The options of one kind the airline can fit today. "None" is not among them.</summary>
        IReadOnlyList<CabinOption> GetOptions(Airline airline, CabinOptionCategory category);

        /// <summary>Seats side by side in this model with this fit.</summary>
        int GetAbreast(AircraftModel model, CabinClass cabinClass, CabinClassFit fit);

        /// <summary>Rows a class takes; the last one need not be full.</summary>
        int GetRows(AircraftModel model, CabinLayout layout, CabinClass cabinClass);

        /// <summary>Cabin length all rows take together, in cm (compare AircraftModel.CabinLength).</summary>
        int GetLengthUsed(AircraftModel model, CabinLayout layout);

        /// <summary>What one seat's type and options cost at today's prices.</summary>
        Price GetSeatExtra(CabinClass cabinClass, CabinClassFit fit);

        /// <summary>What fitting the whole cabin costs, on top of the aircraft itself.</summary>
        Price GetFitOutCost(CabinLayout layout);

        /// <summary>
        /// Only unlocked classes and available fittings, never more seats than the model is certified for,
        /// and no longer than the cabin.
        /// </summary>
        string CheckLayout(Airline airline, AircraftModel model, CabinLayout layout);

        IReadOnlyList<SavedCabinConfiguration> GetSavedConfigurations(Airline airline, AircraftModel model);

        /// <summary>
        /// Saves the cabin under this name, replacing one of the same name for this model. A blank name
        /// gets a numbered one.
        /// </summary>
        SavedCabinConfiguration SaveConfiguration(Airline airline, AircraftModel model, string name, CabinLayout layout);
    }
}
