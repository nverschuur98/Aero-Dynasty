namespace AeroDynasty.Core.Enums
{
    /// <summary>
    /// Low-to-high ordinal (matches natural UI display order - cheapest first). Simulation code that
    /// needs the reverse (cascade/spillover) order references it explicitly rather than relying on
    /// ordinal/reverse-iteration, so cascade direction stays correct even if this is ever reordered.
    /// </summary>
    public enum CabinClass
    {
        Economy,
        PremiumEconomy,
        Business,
        First
    }
}
