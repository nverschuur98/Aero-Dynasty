using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Models.CabinModels
{
    /// <summary>One kind of seat a cabin class can be fitted with, from CabinData.json.</summary>
    public class SeatType
    {
        public string Id { get; }
        public CabinClass CabinClass { get; }
        public string Name { get; }

        /// <summary>Cabin length one row takes, in cm.</summary>
        public int RowLength { get; }

        /// <summary>Seats per row compared with the model's AircraftModel.SeatsAbreast: 0 or lower.</summary>
        public int AbreastChange { get; }

        /// <summary>Per seat, in 1946 money.</summary>
        public Price Price { get; }

        public int FromYear { get; }

        /// <summary>Technology the airline needs first; null when none.</summary>
        public string TechnologyId { get; }

        public SeatType(string id, CabinClass cabinClass, string name, int rowLength, int abreastChange, Price price, int fromYear, string technologyId)
        {
            Id = id;
            CabinClass = cabinClass;
            Name = name;
            RowLength = rowLength;
            AbreastChange = abreastChange;
            Price = price;
            FromYear = fromYear;
            TechnologyId = technologyId;
        }
    }
}
