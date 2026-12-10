using AeroDynasty.Core.Enums;
using System;
using System.Collections.Generic;

namespace AeroDynasty.Core.Models.TechnologyModels
{
    /// <summary>
    /// One node in the technology tree (KSP-style sideways tree, roots on the left). A plain
    /// definitional POCO loaded from the technology data file - all eligibility/effect/penalty logic
    /// belongs in the planned research subsystem, not here (see AeroDynasty.AI/context/technology.md
    /// for the full design and the node inventory).
    ///
    /// Only <see cref="IsResearched"/> changes at runtime, which is why this derives from
    /// <see cref="_BaseModel"/> - every other property is set once at load and never mutated.
    /// </summary>
    public class Technology : _BaseModel
    {
        private bool _isResearched;

        // --- Identity ----------------------------------------------------------------

        /// <summary>
        /// Stable unique key (e.g. "business_class"). Referenced by other technologies'
        /// <see cref="RequiredTechnologyIDs"/> and by save data - never display this to the player,
        /// use <see cref="Name"/>.
        /// </summary>
        public string ID { get; set; }

        /// <summary>Player-facing name, e.g. "Business Class".</summary>
        public string Name { get; set; }

        /// <summary>Player-facing one/two-sentence description of what researching this unlocks or improves.</summary>
        public string Description { get; set; }

        /// <summary>Which tree branch / swim-lane this node sits in - drives grouping and colour on the tree canvas.</summary>
        public TechnologyBranch Branch { get; set; }

        // --- Tree layout (designer-controlled, KSP-style canvas) --------------------

        /// <summary>Horizontal slot on the tree canvas. Roughly era-ordered left-to-right; roots are column 0.</summary>
        public int Column { get; set; }

        /// <summary>
        /// Sub-row within this node's branch band on the tree canvas (0 = top of the band). Branches
        /// render as stacked full-width horizontal bands; the band's Y is computed from branch order,
        /// this is the offset inside it. Two nodes in the same branch that share a <see cref="Column"/>
        /// need different Row values.
        /// </summary>
        public int Row { get; set; }

        // --- Prerequisites --------------------------------------------------------

        /// <summary>
        /// IDs of technologies that must already be researched before this one becomes researchable.
        /// Empty for a root node. AND semantics for this basic model - richer requirement types (OR
        /// groups, licences, fleet-capability gates, calendar-only gates) are described in
        /// technology.md and are deliberately not modelled yet.
        /// </summary>
        public List<string> RequiredTechnologyIDs { get; set; } = new List<string>();

        // --- Date gates --------------------------------------------------------------

        /// <summary>Earliest in-game date this technology can be researched at all. Hard gate.</summary>
        public DateTime AvailableDate { get; set; }

        /// <summary>
        /// The date by which the industry treats this technology as standard equipment. Optional
        /// (null = purely optional forever, never penalised). From this date on, an airline that
        /// hasn't researched it takes a growing "outdated technology" reputation penalty - applied by
        /// the research subsystem, not by this model.
        /// </summary>
        public DateTime? ExpectedDate { get; set; }

        // --- Cost ------------------------------------------------------------------

        /// <summary>
        /// Research points needed to unlock this node. Points accrue monthly from the player's
        /// research budget (see technology.md) - intentionally not a cash price, so a cash windfall
        /// can't buy out the whole tree at once.
        /// </summary>
        public double ResearchCost { get; set; }

        // --- Effects ---------------------------------------------------------------

        /// <summary>
        /// What researching this node does, applied once at unlock time by the research subsystem.
        /// v1 supports <see cref="TechnologyEffectType.UnlocksCabinClass"/> and one-time reputation
        /// bumps only (see AeroDynasty.AI/context/technology.md). Empty for a baseline/marker node.
        /// </summary>
        public List<TechnologyEffect> Effects { get; set; } = new List<TechnologyEffect>();

        // --- Runtime state -----------------------------------------------------------

        /// <summary>
        /// True once the player has spent the research points to unlock this node. Persisted in the
        /// save game. The only mutable property on this type.
        /// </summary>
        public bool IsResearched
        {
            get => _isResearched;
            set
            {
                if (_isResearched == value)
                    return;

                _isResearched = value;
                OnPropertyChanged(nameof(IsResearched));
            }
        }
    }
}
