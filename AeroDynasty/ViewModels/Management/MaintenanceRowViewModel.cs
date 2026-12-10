using System.Globalization;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.ViewModels.Airliners;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>One airliner in the maintenance table.</summary>
    public class MaintenanceRowViewModel
    {
        private const string Nothing = "–";

        private readonly FleetRowViewModel _fleetRow;
        private readonly AirlinerMaintenance _maintenance;

        public string Registration => _fleetRow.Registration;
        public string TypeText => _fleetRow.ModelName;
        public string AgeText => _fleetRow.AgeText;

        public string AgeSurchargeText => Surcharge(_maintenance.AgeFactor);
        public string ProductionSurchargeText => Surcharge(_maintenance.ProductionFactor);
        public bool HasAgeSurcharge => _maintenance.AgeFactor > 1.0;
        public bool HasProductionSurcharge => _maintenance.ProductionFactor > 1.0;
        public bool IsSurcharged => _maintenance.IsSurcharged;

        public string PerBlockHourText => Currency.Default.FormatWhole(_maintenance.PerBlockHour.Amount);

        public bool IsAssigned { get; }
        public string StatusText => IsAssigned ? "Assigned flights" : "Not assigned";

        public MaintenanceRowViewModel(Airliner airliner, AirlinerMaintenance maintenance, bool isAssigned)
        {
            _fleetRow = new FleetRowViewModel(airliner);
            _maintenance = maintenance;
            IsAssigned = isAssigned;
        }

        private static string Surcharge(double factor) =>
            factor > 1.0 ? "+" + (factor - 1.0).ToString("P0", CultureInfo.CurrentCulture) : Nothing;
    }
}
