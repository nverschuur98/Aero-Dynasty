using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Models.CabinModels
{
    /// <summary>
    /// One seat extra (a tray, a screen, a reading light), from CabinData.json. "None" is not in the data:
    /// it is the absence of an option.
    /// </summary>
    public class CabinOption
    {
        public string Id { get; }
        public CabinOptionCategory Category { get; }
        public string Name { get; }

        /// <summary>Per seat, in 1946 money.</summary>
        public Price Price { get; }

        public int FromYear { get; }

        /// <summary>Technology the airline needs first; null when none.</summary>
        public string TechnologyId { get; }

        public CabinOption(string id, CabinOptionCategory category, string name, Price price, int fromYear, string technologyId)
        {
            Id = id;
            Category = category;
            Name = name;
            Price = price;
            FromYear = fromYear;
            TechnologyId = technologyId;
        }
    }
}
