using System;
using System.Globalization;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>One airliner in the fleet table. A cabin with no seats (or a cargo airframe) reads as a dash.</summary>
    public class FleetRowViewModel
    {
        private const string Nothing = "–";

        public Airliner Airliner { get; }

        public string Registration => Airliner.Registration.ReturnValue;
        public string ModelName => Airliner.Model.Name;
        public string TypeText => Airliner.Model.Type.ToString();
        public string EngineText => Airliner.Model.EngineType.ToString();

        public string EconomyText => Seats(Airliner.EconomySeats);
        public string PremiumEconomyText => Seats(Airliner.PremiumEconomySeats);
        public string BusinessText => Seats(Airliner.BusinessSeats);
        public string FirstText => Seats(Airliner.FirstSeats);
        public string TotalSeatsText => Seats(Airliner.EconomySeats + Airliner.PremiumEconomySeats + Airliner.BusinessSeats + Airliner.FirstSeats);

        public string CargoText => Airliner.Model.maxCargo.ToString("N0", CultureInfo.CurrentCulture);
        public string KmText => Airliner.KmFlown.ToString("N0", CultureInfo.CurrentCulture);
        public string BuiltText => Airliner.ProductionDate.Year.ToString(CultureInfo.CurrentCulture);

        /// <summary>Whole years since it was built.</summary>
        public string AgeText
        {
            get
            {
                DateTime now = GameState.Instance.CurrentDate;
                int years = now.Year - Airliner.ProductionDate.Year;
                if (years > 0 && now < Airliner.ProductionDate.AddYears(years))
                    years--;

                if (years <= 0)
                    return "< 1 yr";

                return years == 1 ? "1 yr" : $"{years} yrs";
            }
        }

        public FleetRowViewModel(Airliner airliner)
        {
            Airliner = airliner;
        }

        private static string Seats(int seats) => seats > 0 ? seats.ToString("N0", CultureInfo.CurrentCulture) : Nothing;
    }
}
