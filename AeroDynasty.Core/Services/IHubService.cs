using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using System;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// Airline hubs. <see cref="CheckEstablish"/> and <see cref="Establish"/> are the only places a hub is
    /// granted, so requirements and payments for opening one belong there.
    ///
    /// A Check method changes nothing and returns the problem as a sentence the player could read, or
    /// null. The matching action runs that check itself and either does everything or nothing.
    /// Call from the UI thread only: these change collections the screens are bound to.
    /// </summary>
    public interface IHubService
    {
        /// <summary>
        /// The airports open on <paramref name="date"/> that could be a hub, optionally only those that
        /// belonged to <paramref name="homeNation"/> on that date. Works for any date, not just the game
        /// clock's - the New Game wizard asks before the game exists.
        /// </summary>
        IReadOnlyList<Airport> GetCandidates(Country homeNation, DateTime date, bool homeNationOnly);

        /// <summary>The airport is open today and not already this airline's hub.</summary>
        string CheckEstablish(Airline airline, Airport airport);

        /// <summary>Adds the hub. The airline's first hub is its home hub.</summary>
        OperationResult Establish(Airline airline, Airport airport, DateTime since);
    }
}
