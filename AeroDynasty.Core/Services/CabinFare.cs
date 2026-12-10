using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Services
{
    /// <summary>What a route should charge for one cabin, and whether it sells that cabin at all.</summary>
    public class CabinFare
    {
        public CabinClass CabinClass { get; }
        public Price Price { get; }
        public bool IsOffered { get; }

        public CabinFare(CabinClass cabinClass, Price price, bool isOffered)
        {
            CabinClass = cabinClass;
            Price = price;
            IsOffered = isOffered;
        }
    }
}
