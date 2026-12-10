using AeroDynasty.Core.Models.AirportModels;
using System;

namespace AeroDynasty.Core.Models.AirlineModels
{
    /// <summary>
    /// One of an airline's hubs. Immutable: a hub that moves with its airport (a relocation) is replaced
    /// by a new entry carrying the same <see cref="Since"/>.
    /// </summary>
    public class AirlineHub
    {
        public Airport Airport { get; }

        /// <summary>The game date the airline got this hub.</summary>
        public DateTime Since { get; }

        public AirlineHub(Airport airport, DateTime since)
        {
            Airport = airport;
            Since = since;
        }
    }
}
