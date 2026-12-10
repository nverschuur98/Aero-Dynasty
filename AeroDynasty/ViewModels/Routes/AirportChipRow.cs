using AeroDynasty.Core.Models.AirportModels;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>A quick-pick chip on the create-route page: an airport the player already flies, with how many routes touch it.</summary>
    public class AirportChipRow
    {
        public Airport Airport { get; set; }
        public string Label { get; set; }
    }
}
