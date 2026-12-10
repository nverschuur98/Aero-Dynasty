using System;

namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>A suggested departure time in the planner (a time the airliner is free on every selected day).</summary>
    public class PlannerSuggestion
    {
        public TimeSpan Time { get; set; }
        public string Text { get; set; }

        /// <summary>True when this is the departure time currently entered.</summary>
        public bool IsActive { get; set; }
    }
}
