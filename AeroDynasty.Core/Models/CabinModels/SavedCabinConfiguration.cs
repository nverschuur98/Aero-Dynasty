using AeroDynasty.Core.Models.AircraftModels;

namespace AeroDynasty.Core.Models.CabinModels
{
    /// <summary>A cabin an airline has saved under a name, to fit the same model that way again.</summary>
    public class SavedCabinConfiguration
    {
        public AircraftModel Model { get; }
        public string Name { get; }
        public CabinLayout Cabin { get; }

        public SavedCabinConfiguration(AircraftModel model, string name, CabinLayout cabin)
        {
            Model = model;
            Name = name;
            Cabin = cabin;
        }
    }
}
