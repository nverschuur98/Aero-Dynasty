namespace AeroDynasty.Core.Enums
{
    /// <summary>Where one technology stands for one airline (see ResearchManager.GetState).</summary>
    public enum TechnologyState
    {
        Researched,

        /// <summary>Date reached and prerequisites researched.</summary>
        Available,

        Locked
    }

    /// <summary>
    /// Top-level grouping / swim-lane for a <see cref="Models.TechnologyModels.Technology"/> on the
    /// technology tree. See AeroDynasty.AI/context/technology.md for what each branch covers and for
    /// the full node inventory. Declaration order is the tree canvas's top-to-bottom lane order.
    /// </summary>
    public enum TechnologyBranch
    {
        Seating,
        Entertainment,
        CabinComfort,
        Catering,
        Distribution,
        Airport,
        Loyalty,
        FlightOperations,
        Sustainability
    }

    /// <summary>
    /// The kind of consequence a <see cref="Models.TechnologyModels.TechnologyEffect"/> applies when
    /// its <see cref="Models.TechnologyModels.Technology"/> is researched. v1 supports only these three
    /// (see AeroDynasty.AI/context/technology.md); richer effect types come later.
    /// </summary>
    public enum TechnologyEffectType
    {
        /// <summary>Makes a cabin class sellable on the player's routes (drives Route.SetClassEnabled).</summary>
        UnlocksCabinClass,

        /// <summary>One-time bump to the airline's overall reputation, in star points (see Effect.Amount).</summary>
        Reputation,

        /// <summary>One-time bump to the airline's reputation in one cabin class (Effect.CabinClass + Effect.Amount).</summary>
        ClassReputation
    }
}
