using AeroDynasty.Core.Models.AirportModels;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// The summary shown on the create-route page's From and To cards: code, name, where it is and a few
    /// tags (size, type, longest runway). Always an object - with no airport it shows a placeholder - so
    /// the view never has to handle null.
    /// </summary>
    public class AirportCardViewModel
    {
        public Airport Airport { get; }
        public bool HasAirport => Airport != null;

        public string Code => Airport?.ICAO ?? "----";
        public string Title => Airport?.Name ?? "Choose an airport";
        public string Subtitle => Airport == null ? "Type in the box above, or pick one from the list or the map."
            : (string.IsNullOrWhiteSpace(Airport.Town) ? Airport.Country?.Name : Airport.Town + ", " + Airport.Country?.Name);

        /// <summary>"Large", "International", "Longest runway 3,800 m".</summary>
        public IReadOnlyList<string> Tags { get; }

        public AirportCardViewModel(Airport airport)
        {
            Airport = airport;

            if (airport == null)
            {
                Tags = new List<string>();
                return;
            }

            int longest = airport.LongestRunwayLength;

            Tags = new List<string>
            {
                Spaced(airport.PassengerSize.ToString()),
                Spaced(airport.Type.ToString()),
                longest > 0 ? $"Longest runway {longest:N0} m" : "No runway data"
            };
        }

        /// <summary>"VeryLarge" to "Very Large".</summary>
        private static string Spaced(string name)
        {
            return Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
        }
    }
}
