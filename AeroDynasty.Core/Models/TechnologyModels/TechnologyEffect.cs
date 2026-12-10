using AeroDynasty.Core.Enums;

namespace AeroDynasty.Core.Models.TechnologyModels
{
    /// <summary>
    /// One consequence of researching a <see cref="Technology"/>. Loaded from the technology data file
    /// and applied once, at unlock time, by the research subsystem - this is a plain data record with
    /// no behaviour. v1 covers only the two kinds the thin slice needs: a cabin-class unlock and a
    /// one-time reputation bump (overall or per class). See AeroDynasty.AI/context/technology.md.
    /// </summary>
    public class TechnologyEffect
    {
        public TechnologyEffectType Type { get; set; }

        /// <summary>
        /// Target cabin class for <see cref="TechnologyEffectType.UnlocksCabinClass"/> and
        /// <see cref="TechnologyEffectType.ClassReputation"/>; null for
        /// <see cref="TechnologyEffectType.Reputation"/>.
        /// </summary>
        public CabinClass? CabinClass { get; set; }

        /// <summary>
        /// Star-rating delta (e.g. 0.15) for <see cref="TechnologyEffectType.Reputation"/> /
        /// <see cref="TechnologyEffectType.ClassReputation"/>. Ignored for
        /// <see cref="TechnologyEffectType.UnlocksCabinClass"/>.
        /// </summary>
        public double Amount { get; set; }
    }
}
