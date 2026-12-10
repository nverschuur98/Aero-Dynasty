using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;

namespace AeroDynasty.Core.Models.AirlinerModels
{
    public class Airliner
    {
        // Private vars
        private Registration _registration;
        private AircraftModel _model;
        private Airline _owner;
        private DateTime _productionDate;

        // This specific airliner's own seat configuration, independent of Model.maxPax (which stays a
        // "shopping spec" - the maximum the airframe could ever hold). Defaults to 100% Economy on
        // purchase (see the constructor) - redistributing seats across classes after purchase is a
        // planned feature, not built yet, so this only needs to exist and hold a sane default for now.
        private readonly Dictionary<CabinClass, int> _seats = new Dictionary<CabinClass, int>();

        // Public vars
        public Registration Registration { get => _registration; }
        public AircraftModel Model { get => _model; }
        public Airline Owner { get => _owner; }
        public DateTime ProductionDate { get => _productionDate; }
        public String FormattedProductionDate { get => ProductionDate.ToString("dd-MMM-yyyy"); }

        // Read-only passthroughs for the 4 classes (rather than binding XAML to GetSeats(CabinClass)
        // directly, which WPF can't do without a converter) - e.g. FleetView's per-class columns.
        public int EconomySeats => GetSeats(CabinClass.Economy);
        public int PremiumEconomySeats => GetSeats(CabinClass.PremiumEconomy);
        public int BusinessSeats => GetSeats(CabinClass.Business);
        public int FirstSeats => GetSeats(CabinClass.First);

        /// <summary>
        /// Create a new airliner
        /// </summary>
        /// <param name="registration"></param>
        /// <param name="model"></param>
        /// <param name="owner"></param>
        /// <param name="productionDate"></param>
        public Airliner(Registration registration, AircraftModel model, Airline owner, DateTime productionDate )
        {
            _registration = registration;
            _model = model;
            _owner = owner;
            _productionDate = productionDate;

            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                _seats[cabinClass] = cabinClass == CabinClass.Economy ? model.maxPax : 0;
        }

        public int GetSeats(CabinClass cabinClass) => _seats[cabinClass];
        public void SetSeats(CabinClass cabinClass, int seats) => _seats[cabinClass] = seats;

        // Public funcs 
        public bool CanExecuteRoute(Route route)
        {
            // Check if distance is not beyond reach
            if (route.Distance > this.Model.maxRange)
                return false;

            // Check if runway length is minimum requirement
            // TO DO, implement runway length at airport model.

            // All conditions are met
            return true;
        }
    }
}
