using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>
    /// One row of the manufacturers table: the manufacturer plus what the player wants to know before
    /// opening it. A snapshot taken when the page is built. A value of zero reads as a dash.
    /// </summary>
    public class ManufacturerRowViewModel
    {
        private const string Nothing = "–";

        public Manufacturer Manufacturer { get; }

        public string Name => Manufacturer.Name;
        public string CountryName => Manufacturer.Country?.Name;
        public string FoundedYear => Manufacturer.FoundingDate.Year.ToString(CultureInfo.CurrentCulture);

        /// <summary>Models on sale on the current game date (IFleetService.GetModelsOnSale).</summary>
        public string OrderableText { get; }

        /// <summary>The lowest current price among the orderable models.</summary>
        public string CheapestText { get; }

        /// <summary>How many of the player's airliners are theirs.</summary>
        public string InFleetText { get; }

        public ManufacturerRowViewModel(Manufacturer manufacturer, Airline player)
        {
            Manufacturer = manufacturer;

            List<AircraftModel> orderable = new FleetService().GetModelsOnSale()
                .Where(m => m.Manufacturer == manufacturer)
                .ToList();

            int owned = GameData.Instance.Airliners
                .Count(a => a.Owner == player && a.Model.Manufacturer == manufacturer);

            var cheapest = orderable.OrderBy(m => m.Price.Amount).FirstOrDefault()?.Price;

            OrderableText = orderable.Count > 0 ? orderable.Count.ToString("N0", CultureInfo.CurrentCulture) : Nothing;
            CheapestText = cheapest != null ? cheapest.Currency.FormatWhole(cheapest.Amount) : Nothing;
            InFleetText = owned > 0 ? owned.ToString("N0", CultureInfo.CurrentCulture) : Nothing;
        }
    }
}
