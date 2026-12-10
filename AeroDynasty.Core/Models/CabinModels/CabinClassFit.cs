namespace AeroDynasty.Core.Models.CabinModels
{
    /// <summary>
    /// How the seats of one cabin class are fitted, as CabinData.json ids. Null means the standard seat,
    /// or no option, so an airliner from before cabins could be fitted needs no data of its own.
    /// </summary>
    public class CabinClassFit
    {
        public static readonly CabinClassFit Standard = new CabinClassFit(null, null, null, null);

        public string SeatTypeId { get; }
        public string TrayId { get; }
        public string ScreenId { get; }
        public string LightId { get; }

        public bool IsStandard => SeatTypeId == null && TrayId == null && ScreenId == null && LightId == null;

        public CabinClassFit(string seatTypeId, string trayId, string screenId, string lightId)
        {
            SeatTypeId = seatTypeId;
            TrayId = trayId;
            ScreenId = screenId;
            LightId = lightId;
        }
    }
}
