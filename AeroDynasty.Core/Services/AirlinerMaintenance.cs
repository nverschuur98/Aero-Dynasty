using AeroDynasty.Core.Models.Core;

namespace AeroDynasty.Core.Services
{
    /// <summary>One airliner's maintenance as of today: its surcharges and what an hour of it costs.</summary>
    public class AirlinerMaintenance
    {
        /// <summary>1.0 = no age surcharge, 1.13 = 13% on top.</summary>
        public double AgeFactor { get; }

        /// <summary>1.0 while the type is still built.</summary>
        public double ProductionFactor { get; }

        /// <summary>Positive amount, per block hour (flying plus taxiing), both surcharges included.</summary>
        public Price PerBlockHour { get; }

        public bool IsSurcharged => AgeFactor > 1.0 || ProductionFactor > 1.0;

        public AirlinerMaintenance(double ageFactor, double productionFactor, Price perBlockHour)
        {
            AgeFactor = ageFactor;
            ProductionFactor = productionFactor;
            PerBlockHour = perBlockHour;
        }
    }
}
