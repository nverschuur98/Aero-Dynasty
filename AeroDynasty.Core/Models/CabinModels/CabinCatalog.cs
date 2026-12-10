using AeroDynasty.Core.Enums;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Models.CabinModels
{
    /// <summary>Everything CabinData.json offers. What an airline may use today is a question for a service.</summary>
    public class CabinCatalog
    {
        public IReadOnlyList<SeatType> SeatTypes { get; }
        public IReadOnlyList<CabinOption> Options { get; }

        public CabinCatalog(IReadOnlyList<SeatType> seatTypes, IReadOnlyList<CabinOption> options)
        {
            SeatTypes = seatTypes;
            Options = options;
        }

        /// <summary>The seat type with this id. Null or unknown gives the class's standard seat: the first listed.</summary>
        public SeatType GetSeatType(CabinClass cabinClass, string id)
        {
            return SeatTypes.FirstOrDefault(s => s.CabinClass == cabinClass && s.Id == id)
                ?? SeatTypes.First(s => s.CabinClass == cabinClass);
        }

        /// <summary>The option with this id; null means none.</summary>
        public CabinOption GetOption(string id) => Options.FirstOrDefault(o => o.Id == id);
    }
}
