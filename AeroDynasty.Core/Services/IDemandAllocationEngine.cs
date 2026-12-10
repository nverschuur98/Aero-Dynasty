using AeroDynasty.Core.Enums;
using System.Collections.Generic;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// Divides the passengers of one direction on one day over the flights offered. Pure: it reads
    /// nothing but its arguments (no GameData, no clock, no randomness) and changes none of them, so
    /// the daily simulation can call it from several threads and an estimate can use the same maths.
    /// </summary>
    public interface IDemandAllocationEngine
    {
        /// <summary>
        /// Returns the passengers per flight per cabin, in the order of <paramref name="offers"/>. Each
        /// entry holds exactly the cabins of that offer, including the ones nobody boarded.
        /// </summary>
        IReadOnlyList<IReadOnlyDictionary<CabinClass, int>> Allocate(int totalDemand, IReadOnlyList<DemandOffer> offers);
    }
}
