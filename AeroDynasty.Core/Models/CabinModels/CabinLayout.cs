using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Models.CabinModels
{
    /// <summary>
    /// A whole cabin: seats and fit per class. Immutable, so an order line, a used listing and an
    /// airliner can hand the same one around.
    /// </summary>
    public class CabinLayout
    {
        private readonly Dictionary<CabinClass, int> _seats = new Dictionary<CabinClass, int>();
        private readonly Dictionary<CabinClass, CabinClassFit> _fits = new Dictionary<CabinClass, CabinClassFit>();

        public CabinLayout(Func<CabinClass, int> seats, Func<CabinClass, CabinClassFit> fit = null)
        {
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                _seats[cabinClass] = seats(cabinClass);
                _fits[cabinClass] = fit?.Invoke(cabinClass) ?? CabinClassFit.Standard;
            }
        }

        public int GetSeats(CabinClass cabinClass) => _seats[cabinClass];
        public CabinClassFit GetFit(CabinClass cabinClass) => _fits[cabinClass];
        public int TotalSeats => _seats.Values.Sum();

        /// <summary>The same seats, fitted the same way.</summary>
        public bool SameAs(CabinLayout other)
        {
            return other != null && _seats.Keys.All(c =>
            {
                CabinClassFit a = _fits[c], b = other._fits[c];

                // How a class without seats is fitted makes no difference
                return _seats[c] == other._seats[c] && (_seats[c] == 0
                    || (a.SeatTypeId == b.SeatTypeId && a.TrayId == b.TrayId && a.ScreenId == b.ScreenId && a.LightId == b.LightId));
            });
        }

        /// <summary>What a model is delivered with when nothing is chosen: all standard Economy.</summary>
        public static CabinLayout CreateDefault(AircraftModel model)
        {
            return new CabinLayout(c => c == CabinClass.Economy ? model.maxPax : 0);
        }
    }
}
