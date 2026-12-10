using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlinerModels;
using System.Linq;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>
    /// How the four cabin classes are named on screen: the standard airline letters (Y, W, J, F) and
    /// the full names. One place, so the route planner, the price popup and the route page can't
    /// drift apart. (RouteViewModel still keeps its own private copy of the "Premium Economy" label;
    /// it can move here when next touched.)
    /// </summary>
    public static class CabinClassInfo
    {
        /// <summary>Lowest to highest, the order cabins are listed in lists and cards.</summary>
        public static readonly CabinClass[] AllClasses =
        {
            CabinClass.Economy, CabinClass.PremiumEconomy, CabinClass.Business, CabinClass.First
        };

        /// <summary>Highest to lowest, the order a seat configuration is written in ("J24 / Y156").</summary>
        public static readonly CabinClass[] ConfigOrder =
        {
            CabinClass.First, CabinClass.Business, CabinClass.PremiumEconomy, CabinClass.Economy
        };

        /// <summary>The standard one-letter code: Y economy, W premium economy, J business, F first.</summary>
        public static string Code(CabinClass cabinClass)
        {
            switch (cabinClass)
            {
                case CabinClass.PremiumEconomy: return "W";
                case CabinClass.Business: return "J";
                case CabinClass.First: return "F";
                default: return "Y";
            }
        }

        public static string Label(CabinClass cabinClass)
        {
            return cabinClass == CabinClass.PremiumEconomy ? "Premium Economy" : cabinClass.ToString();
        }

        /// <summary>An airliner's seat layout, highest cabin first: "J24 / Y156". Cabins with no seats are left out.</summary>
        public static string FormatConfig(Airliner airliner)
        {
            string[] parts = ConfigOrder
                .Where(c => airliner.GetSeats(c) > 0)
                .Select(c => Code(c) + airliner.GetSeats(c))
                .ToArray();

            return parts.Length == 0 ? "No seats" : string.Join(" / ", parts);
        }
    }
}
