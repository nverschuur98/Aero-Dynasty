using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;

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
        // "shopping spec" - the maximum the airframe could ever hold). Defaults to 100% Economy (see the
        // constructor); ApplyLayout sets a chosen cabin on delivery. Refitting afterwards is not built.
        private readonly Dictionary<CabinClass, int> _seats = new Dictionary<CabinClass, int>();
        private readonly Dictionary<CabinClass, CabinClassFit> _fits = new Dictionary<CabinClass, CabinClassFit>();

        // Public vars
        public Registration Registration { get => _registration; }
        public AircraftModel Model { get => _model; }
        public Airline Owner { get => _owner; }
        public DateTime ProductionDate { get => _productionDate; }

        /// <summary>Distance flown over its whole life, added to after every flight.</summary>
        public double KmFlown { get; private set; }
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

            ApplyLayout(CabinLayout.CreateDefault(model));
        }

        /// <summary>The seats a newly delivered airliner of this model has in a cabin: all of them Economy.</summary>
        public static int GetDefaultSeats(AircraftModel model, CabinClass cabinClass) => cabinClass == CabinClass.Economy ? model.maxPax : 0;

        public int GetSeats(CabinClass cabinClass) => _seats[cabinClass];
        public void SetSeats(CabinClass cabinClass, int seats) => _seats[cabinClass] = seats;

        public CabinClassFit GetFit(CabinClass cabinClass) => _fits[cabinClass];
        public void SetFit(CabinClass cabinClass, CabinClassFit fit) => _fits[cabinClass] = fit ?? CabinClassFit.Standard;

        /// <summary>The whole cabin as it is now.</summary>
        public CabinLayout GetLayout() => new CabinLayout(GetSeats, GetFit);

        public void ApplyLayout(CabinLayout layout)
        {
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                _seats[cabinClass] = layout.GetSeats(cabinClass);
                _fits[cabinClass] = layout.GetFit(cabinClass);
            }
        }

        public void AddKmFlown(double km) => KmFlown += km;
    }
}
