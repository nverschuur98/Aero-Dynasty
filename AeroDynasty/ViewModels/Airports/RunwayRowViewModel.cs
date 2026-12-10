using System.Collections.Generic;
using System.Linq;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirportModels;

namespace AeroDynasty.ViewModels.Airports
{
    /// <summary>
    /// One runway on the airport page, with a warning naming the aircraft in the player's fleet that need
    /// a longer one (length only - surface limits are not modelled).
    /// </summary>
    public class RunwayRowViewModel
    {
        public string Name { get; }
        public string LengthText { get; }
        public string SurfaceText { get; }

        public bool HasWarning => WarningText != null;
        public string WarningText { get; }
        public string WarningDetail { get; }

        public RunwayRowViewModel(Runway runway, IEnumerable<AircraftModel> playerModels)
        {
            Name = runway.Name;
            LengthText = runway.Length.ToString("N0");
            SurfaceText = runway.Surface.ToString();

            List<AircraftModel> tooLong = playerModels.Where(m => m.minRunwayLength > runway.Length).ToList();
            if (tooLong.Count == 0)
                return;

            WarningText = tooLong.Count == 1 ? $"Too short for {tooLong[0].Name}" : $"Too short for {tooLong.Count} types";
            WarningDetail = string.Join("\n", tooLong.Select(m => $"{m.Name} needs {m.minRunwayLength:N0} m"));
        }
    }
}
