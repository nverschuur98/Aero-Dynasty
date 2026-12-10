namespace AeroDynasty.Core.Models.RouteModels
{
    /// <summary>
    /// Whether a Route offers a given CabinClass, expressed as a _PeriodModel (the same StartDate/
    /// EndDate/IsActive shape Airport/AircraftModel already use) rather than a plain bool - a
    /// placeholder for the planned technology-unlock-by-year system. Today Route.SetClassEnabled is
    /// the only thing that ever touches the period (a manual on/off toggle, using DateTime.MinValue/
    /// MaxValue as an "always"/"never" range - see its doc comment). Once the tech-unlock system
    /// exists, it can set StartDate to the class's real unlock year instead, and the daily
    /// GameTasks.CheckIsActive sweep (see Route.CheckClassAvailability) will flip IsActive on its own
    /// the moment the game clock reaches it, with no other code needing to change.
    /// </summary>
    public class CabinClassAvailability : _PeriodModel
    {
    }
}
