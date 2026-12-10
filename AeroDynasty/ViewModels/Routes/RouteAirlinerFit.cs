namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One of the player's airliners in the create-route preview: can it fly this pair, and if so how
    /// long is a flight - or why not. A plain view-object, same pattern as ClassPricingRow.
    /// </summary>
    public class RouteAirlinerFit
    {
        public string Registration { get; set; }
        public string ModelName { get; set; }

        /// <summary>"1h 05m each way", or "range 560 km: too short" / "runway too short".</summary>
        public string ResultText { get; set; }

        /// <summary>The full reason (Route.GetAirlinerProblem), for a tooltip; null when it can fly the route.</summary>
        public string Problem { get; set; }

        public bool IsOk { get; set; }
    }
}
