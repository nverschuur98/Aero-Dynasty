using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.CabinModels;
using System;

namespace AeroDynasty.Core.Models.AirlinerModels
{
    /// <summary>
    /// A new aircraft that is paid for and not delivered yet. It has no registration and flies nothing
    /// until it becomes an <see cref="Airliner"/> on its delivery date.
    /// </summary>
    public class AircraftOnOrder
    {
        public AircraftModel Model { get; }
        public CabinLayout Cabin { get; }
        public DateTime OrderedOn { get; }
        public DateTime DeliveryDate { get; }

        public AircraftOnOrder(AircraftModel model, CabinLayout cabin, DateTime orderedOn, DateTime deliveryDate)
        {
            Model = model;
            Cabin = cabin;
            OrderedOn = orderedOn;
            DeliveryDate = deliveryDate;
        }
    }
}
