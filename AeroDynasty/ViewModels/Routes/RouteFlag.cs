using AeroDynasty.WPF.Views.Shared;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One warning tag on a route's row in the routes overview ("No round trips yet", "Losing money", ...).
    /// A plain view-object, same pattern as ClassPricingRow/CabinShareRow; a route has an attention flag
    /// exactly when it has at least one of these.
    /// </summary>
    public class RouteFlag
    {
        public string Text { get; set; }
        public NoticeSeverity Severity { get; set; }
    }
}
