using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.RouteModels;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// Owns the January full route-demand recalculation's "precompute ahead of the boundary, then
    /// atomically swap in" lifecycle, and is the single serialization point for every operation that
    /// mutates GameData.Instance.RouteDemands.
    ///
    /// Why this exists: GameTasks.RunFullRouteDemandSweep is an O(active-airports^2) rediscovery sweep
    /// - unavoidably the most expensive task in the game - and used to run reactively exactly on
    /// January 1st, either blocking the whole game clock (the original bug) or, in an earlier fix,
    /// running in the background but mutating the *live* list in place while it ran - meaning a route
    /// execution landing mid-sweep could see a blend of already-recalculated and not-yet-recalculated
    /// routes for however long the sweep took. This class removes that window entirely on any machine
    /// fast enough to finish precomputing before the boundary: CheckSchedule, called once per game day,
    /// starts building a completely independent "shadow" set of RouteDemand well ahead of the target
    /// January 1st (see PrecomputeLeadDays), and the moment that date actually arrives, swaps the
    /// shadow in as one atomic reference assignment - readers see either the fully-old or the
    /// fully-new set, never a mix. If the shadow isn't finished by the boundary (a genuinely slow
    /// machine, or a precompute that started too late), the swap awaits it right there - the same
    /// "freeze" behavior the game always had for this task, but now only in that fallback case instead
    /// of every year.
    ///
    /// Airport opens/closes complicate this: they mutate RouteDemand incrementally, and can happen at
    /// any time - including while a shadow build is in flight. GameTasks.RecalculateRouteDemandForAirports
    /// (every airport that changed activity on a given day, batched into one call - see its own doc
    /// comment for why that matters) applies its changes to the live list AND, via ApplyToShadow, to the
    /// in-progress shadow too (if any) - so a shadow that started before an airport opened doesn't
    /// silently omit it once swapped in, and the swap itself never needs to reconcile anything.
    /// </summary>
    internal static class RouteDemandScheduler
    {
        // How many days ahead of the boundary date to start precomputing. Deliberately generous:
        // since airport opens/closes during the precompute window are mirrored into the in-progress
        // shadow (see ApplyToShadow), a longer lead time costs nothing in staleness - it just gives
        // slower machines more runway to finish before the boundary actually arrives.
        private const int PrecomputeLeadDays = 7;

        // Serializes every mutation of GameData.Instance.RouteDemands - the final shadow-swap, and
        // each incremental per-airport open/close - so they can never interleave with each other. This
        // is what stops two airports opening on the same day from creating duplicate RouteDemand
        // entries for the same pair: each incremental update takes its own before-mutation snapshot of
        // the live list, and without this gate, two overlapping updates could both see "doesn't exist
        // yet" and both add it.
        public static readonly SemaphoreSlim MutationGate = new SemaphoreSlim(1, 1);

        private static DateTime? _shadowTargetDate;
        private static Task _shadowBuildTask;
        private static ConcurrentDictionary<(Airport, Airport), RouteDemand> _shadowLookup;
        private static List<RouteDemand> _shadowList;

        /// <summary>
        /// Called once per game day (see GameTasks.CheckIsActive). Starts precomputing the next
        /// January's full recalculation once within PrecomputeLeadDays of it, and performs the actual
        /// swap the moment that January 1st arrives.
        /// </summary>
        public static async Task CheckSchedule(DateTime currentDate)
        {
            bool todayIsBoundary = currentDate.Month == 1 && currentDate.Day == 1;
            DateTime targetBoundary = new DateTime(todayIsBoundary ? currentDate.Year : currentDate.Year + 1, 1, 1);

            if (_shadowTargetDate != targetBoundary && (targetBoundary - currentDate).TotalDays <= PrecomputeLeadDays)
                StartShadowBuild(targetBoundary);

            if (todayIsBoundary && _shadowTargetDate == targetBoundary)
                await FinishAndSwap(targetBoundary);
        }

        private static void StartShadowBuild(DateTime targetBoundary)
        {
            _shadowTargetDate = targetBoundary;
            _shadowLookup = new ConcurrentDictionary<(Airport, Airport), RouteDemand>();
            _shadowList = new List<RouteDemand>();

            GameLogger.Log($"CalculateRouteDemand: starting background precompute for the {targetBoundary:yyyy-MM-dd} full recalculation.");

            _shadowBuildTask = Task.Run(() => GameTasks.RunFullRouteDemandSweep(_shadowLookup, _shadowList));
        }

        /// <summary>
        /// Mirrors one day's airport open/close reactions into the in-progress shadow build, if any -
        /// called from GameTasks.RecalculateRouteDemandForAirports right after it applies the same
        /// changes to the live list. A no-op when no shadow is currently being built.
        /// </summary>
        public static void ApplyToShadow(Action<ConcurrentDictionary<(Airport, Airport), RouteDemand>, List<RouteDemand>> apply)
        {
            if (_shadowList == null)
                return;

            apply(_shadowLookup, _shadowList);
        }

        private static async Task FinishAndSwap(DateTime targetBoundary)
        {
            Task buildTask = _shadowBuildTask;

            await MutationGate.WaitAsync();
            try
            {
                // If the precompute isn't finished yet, this await is the "freeze" fallback - the
                // game clock waits here until it's done, same as the game always did for this task,
                // but now only on a machine too slow to finish within the lead window.
                await buildTask;

                List<RouteDemand> shadowList = _shadowList;
                ConcurrentDictionary<(Airport, Airport), RouteDemand> shadowLookup = _shadowLookup;

                // Self-heals exactly the failure mode a player would otherwise only notice much later
                // as "a route's demand silently vanished" (confirmed for real in play on 2026-08-28 -
                // a genuine, still-not-root-caused gap between the background sweep/ApplyToShadow
                // mirroring and what actually ends up in the shadow, on the order of thousands of
                // pairs some years). Every (Origin, Destination) pair that was in the live list right
                // before this swap, whose airports are both still active today, is mathematically
                // guaranteed to still qualify: RouteDemand.IsBelowDemandFloor depends only on each
                // pair's fixed BaseFactor - distance/size/type, none of which change for two airports
                // that are simply still open - never on globalPassengers' actual value or when it's
                // checked (see that property's own doc comment). So a pair that qualified before is
                // never legitimately re-excluded later; if it's missing
                // from the shadow, it can only be because the recalculation never reached it, not
                // because it stopped deserving to exist. Recomputing and adding it back in directly
                // here - the exact same RecalculateRouteDemandPair every other addition already goes
                // through - closes that gap at the only point that actually matters (the moment this
                // becomes the live set) regardless of which upstream race caused the miss.
                List<RouteDemand> preSwapLive = GameData.Instance.RouteDemands;
                HashSet<(Airport, Airport)> newKeys = new HashSet<(Airport, Airport)>(shadowList.Select(rd => (rd.Origin, rd.Destination)));
                List<RouteDemand> missingPairs;

                lock (preSwapLive)
                {
                    missingPairs = preSwapLive
                        .Where(rd => rd.Origin.IsActive && rd.Destination.IsActive && !newKeys.Contains((rd.Origin, rd.Destination)))
                        .ToList();
                }

                if (missingPairs.Count > 0)
                {
                    GameLogger.Log($"CalculateRouteDemand: {missingPairs.Count} route-demand pair(s) present before the {targetBoundary:yyyy-MM-dd} swap were missing from the newly-computed set - recomputing and re-adding them directly, e.g. {string.Join(", ", missingPairs.Take(10).Select(p => $"{p.Origin.ICAO}-{p.Destination.ICAO}"))}.");

                    double globalPassengers = GameData.Instance.GlobalModifiers.CurrentGlobalPassengers;

                    foreach (RouteDemand missing in missingPairs)
                        GameTasks.RecalculateRouteDemandPair(missing.Origin, missing.Destination, globalPassengers, shadowLookup, shadowList);
                }

                // Deduplicate as a final safety net - a residual, narrow race between the shadow
                // build's own parallel batches and a same-instant incremental update targeting the
                // exact same pair could in theory leave two entries for one (Origin, Destination); this
                // guarantees the swapped-in list never carries that forward regardless of how it arose.
                GameData.Instance.RouteDemands = GameTasks.DeduplicateRouteDemands(shadowList);

                _shadowTargetDate = null;
                _shadowBuildTask = null;
                _shadowLookup = null;
                _shadowList = null;

                GameLogger.Log($"CalculateRouteDemand: swapped in the precomputed {targetBoundary:yyyy-MM-dd} full recalculation ({shadowList.Count} routes).");
            }
            finally
            {
                MutationGate.Release();
            }
        }
    }
}
