namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// One cabin class's row in the Route detail page's Pricing panel - read-only display, same
    /// "flat list of small row view-objects built once per page load" pattern as StatTableRow/
    /// TrendSeries/DonutSlice. Not two-way bound to Route - editing an existing route's price/enabled
    /// state isn't wired up anywhere yet (EditRouteViewModel.SaveRoute has a standing
    /// "TODO: Implement updating of route" for the non-new-route path), so this only reflects
    /// Route's current per-class state at the time RouteViewModel built it.
    /// </summary>
    public class ClassPricingRow
    {
        public string Label { get; set; }
        public bool IsEnabled { get; set; }
        public string Price { get; set; }
        public string TargetPrice { get; set; }
        public string DemandCaptured { get; set; }

        // Added 2026-12-09 for the redesigned Pricing panel, which draws each cabin's price against
        // the market rate on a MarketGauge instead of in a table - the gauge needs the numbers, not
        // the formatted strings above. (The editing itself now lives in RoutePricesViewModel.)

        /// <summary>The standard cabin letter, e.g. "Y".</summary>
        public string Code { get; set; }

        /// <summary>What the route charges now, as a number (for the gauge).</summary>
        public double CurrentValue { get; set; }

        /// <summary>What the market pays on average for this cabin, as a number (for the gauge).</summary>
        public double MarketValue { get; set; }

        /// <summary>e.g. "market $92.00".</summary>
        public string MarketText { get; set; }
    }
}
