using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using System;

namespace AeroDynasty.Core.Models.AirlinerModels
{
    /// <summary>
    /// A second-hand airliner offered for sale. Not an <see cref="Airliner"/>: it only becomes one, with a
    /// registration of the buyer's country, once bought. See AeroDynasty.AI/context/used_market_plan.md.
    /// </summary>
    public class UsedAircraftListing
    {
        public AircraftModel Model { get; }
        public DateTime ProductionDate { get; }
        public double KmFlown { get; }
        public CabinLayout Cabin { get; }
        public string SellerName { get; }

        /// <summary>The registration it flies under now, as text.</summary>
        public string SellerRegistration { get; }

        public DateTime ListedOn { get; }

        /// <summary>Fixed when listed.</summary>
        public Price AskingPrice { get; }

        public UsedAircraftListing(AircraftModel model, DateTime productionDate, double kmFlown, CabinLayout cabin,
            string sellerName, string sellerRegistration, DateTime listedOn, Price askingPrice)
        {
            Model = model;
            ProductionDate = productionDate;
            KmFlown = kmFlown;
            Cabin = cabin;
            SellerName = sellerName;
            SellerRegistration = sellerRegistration;
            ListedOn = listedOn;
            AskingPrice = askingPrice;
        }
    }
}
