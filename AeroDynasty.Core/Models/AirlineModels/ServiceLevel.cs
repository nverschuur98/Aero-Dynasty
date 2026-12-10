using AeroDynasty.Core.Enums;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Models.AirlineModels
{
    /// <summary>
    /// A named choice of cabin crew and catering that routes are assigned to. Immutable: a change makes a
    /// new object with the same <see cref="Id"/>, and the airline's whole list is swapped, so the
    /// simulation's parallel route groups never see a half-edited level.
    /// </summary>
    public class ServiceLevel
    {
        /// <summary>The id of the level every airline has and cannot delete.</summary>
        public const string StandardId = "standard";

        private readonly Dictionary<CabinClass, CateringLevel> _catering;

        /// <summary>What routes and saves refer to, so a level can be renamed.</summary>
        public string Id { get; }
        public string Name { get; }
        public CabinCrewLevel Crew { get; }

        public bool IsStandard => Id == StandardId;

        /// <param name="catering">
        /// A cabin left out gets Basic. Ignored when <paramref name="crew"/> is None: with nobody to serve
        /// it, every cabin's catering is None.
        /// </param>
        public ServiceLevel(string id, string name, CabinCrewLevel crew, IReadOnlyDictionary<CabinClass, CateringLevel> catering = null)
        {
            Id = id;
            Name = name;
            Crew = crew;
            _catering = Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>().ToDictionary(
                cabin => cabin,
                cabin => crew == CabinCrewLevel.None ? CateringLevel.None
                    : catering != null && catering.TryGetValue(cabin, out CateringLevel level) ? level : CateringLevel.Basic);
        }

        public CateringLevel GetCatering(CabinClass cabinClass) => _catering[cabinClass];

        /// <summary>This level's crew and catering under another id and name.</summary>
        public ServiceLevel CopyAs(string id, string name) => new ServiceLevel(id, name, Crew, _catering);

        /// <summary>Typical crew and Basic catering everywhere: what flying cost before service levels existed.</summary>
        public static ServiceLevel CreateStandard() => new ServiceLevel(StandardId, "Standard", CabinCrewLevel.Standard);
    }
}
