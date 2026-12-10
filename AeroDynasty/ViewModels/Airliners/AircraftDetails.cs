using System;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>
    /// What the aircraft details popup shows: a type on sale, an airliner of a fleet or a used one. Whatever
    /// does not apply is left null and reads as blank, so every aircraft gets the same screen.
    /// </summary>
    public class AircraftDetails
    {
        public AircraftModel Model { get; private set; }
        public string Registration { get; private set; }
        public DateTime? ProductionDate { get; private set; }
        public double? KmFlown { get; private set; }
        public CabinLayout Cabin { get; private set; }

        /// <summary>What it costs to buy; null when it is not for sale.</summary>
        public Price Price { get; private set; }
        public string Delivery { get; private set; }

        public string Status { get; private set; }
        public string Owner { get; private set; }
        public Price MaintenancePerBlockHour { get; private set; }
        /// <summary>1.0 = no age surcharge, as AirlinerMaintenance.AgeFactor.</summary>
        public double? AgeFactor { get; private set; }

        /// <summary>A type as the manufacturer sells it.</summary>
        public static AircraftDetails ForNew(AircraftModel model)
        {
            return new AircraftDetails
            {
                Model = model,
                Cabin = CabinLayout.CreateDefault(model),
                Price = model.Price,
                Delivery = FleetService.GetDeliveryDate(model).ToString("dd-MMM-yyyy")
            };
        }

        public static AircraftDetails ForAirliner(Airliner airliner)
        {
            IFleetService fleet = new FleetService();
            AirlinerMaintenance maintenance = fleet.GetMaintenance(airliner);
            double utilisation = fleet.GetWeeklyUtilisation(airliner);

            return new AircraftDetails
            {
                Model = airliner.Model,
                Registration = airliner.Registration.ReturnValue,
                ProductionDate = airliner.ProductionDate,
                KmFlown = airliner.KmFlown,
                Cabin = airliner.GetLayout(),
                Status = utilisation > 0 ? $"Flying {utilisation:P0} of the week" : "Not assigned",
                Owner = airliner.Owner.Name,
                MaintenancePerBlockHour = maintenance.PerBlockHour,
                AgeFactor = maintenance.AgeFactor
            };
        }

        public static AircraftDetails ForListing(UsedAircraftListing listing)
        {
            return new AircraftDetails
            {
                Model = listing.Model,
                Registration = listing.SellerRegistration,
                ProductionDate = listing.ProductionDate,
                KmFlown = listing.KmFlown,
                Cabin = listing.Cabin,
                Price = listing.AskingPrice,
                Delivery = "At once",
                Owner = listing.SellerName,
                AgeFactor = new FleetService().GetMaintenance(listing.Model, listing.ProductionDate).AgeFactor
            };
        }
    }
}
