using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Models.TechnologyModels;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// The research subsystem: monthly research-point accrual + budget charge, the unlock action,
    /// effect application, and the "outdated technology" reputation drag. Registered as a monthly task
    /// by <see cref="GameData"/>.RegisterGameTasks. v1 drives only the human player's airline. Static -
    /// mirrors <see cref="GameTasks"/>' task-method style; it holds no state, everything lives on
    /// <see cref="Airline"/>. See AeroDynasty.AI/context/technology_plan.md.
    ///
    /// (Inflation-indexed pricing - the January price escalation for the "inflation_indexed_pricing"
    /// node - is added here in step 8, once GameData.Inflations exists.)
    ///
    /// Public (not internal like GameTasks) because the Research screen in the App project drives
    /// TryResearch / GetOutdatedTechDrag / OutdatedTechnologies directly.
    /// </summary>
    public static class ResearchManager
    {
        private const double DragPerTech = 0.1;
        private const double MaxDrag = 1.0;
        private const string InflationTechId = "inflation_indexed_pricing";

        /// <summary>Monthly: accrue points from the budget and charge the budget as a company cost.</summary>
        internal static async Task ProcessMonthly()
        {
            Airline player = GameData.Instance.UserData.Airline;
            if (player == null)
                return;

            DateTime now = GameState.Instance.CurrentDate;
            DateTime monthStart = new DateTime(now.Year, now.Month, 1);

            player.Research.ResearchPoints += player.Research.MonthlyPointYield();

            Price charge = player.Research.MonthlyBudget * -1;
            player.addCash(charge);
            player.Finances[AirlineFinances.ResearchCosts].Add(monthStart, charge.Amount);

            if (now.Month == 1)
                ApplyInflationIndexing(player, now.Year);

            await Task.CompletedTask;
        }

        /// <summary>
        /// If the airline has researched "inflation_indexed_pricing", raises every one of its routes'
        /// per-class ticket prices by the given year's inflation rate - so the player's nominal fares
        /// keep pace instead of eroding. Called each January from <see cref="ProcessMonthly"/>.
        /// </summary>
        private static void ApplyInflationIndexing(Airline airline, int year)
        {
            if (!airline.ResearchedTechnologyIDs.Contains(InflationTechId))
                return;

            if (GameData.Instance.Inflations == null || !GameData.Instance.Inflations.TryGetValue(year, out double rate))
                return;

            foreach (Route route in GameData.Instance.Routes.Where(r => r.Owner == airline))
                foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                    route.GetTicketPrice(cabinClass).calcInflation(rate);
        }

        /// <summary>
        /// Attempts to research <paramref name="tech"/> for the human player: checks availability date,
        /// prerequisites, and point balance; on success deducts the points, records it, flips the
        /// convenience mirror flag, and applies the node's effects. Returns whether it happened.
        /// </summary>
        public static bool TryResearch(Technology tech)
        {
            Airline player = GameData.Instance.UserData.Airline;
            if (player == null || tech == null || tech.IsResearched)
                return false;

            if (GameState.Instance.CurrentDate < tech.AvailableDate)
                return false;

            if (!tech.RequiredTechnologyIDs.All(id => player.ResearchedTechnologyIDs.Contains(id)))
                return false;

            if (player.Research.ResearchPoints < tech.ResearchCost)
                return false;

            player.Research.ResearchPoints -= tech.ResearchCost;
            player.ResearchedTechnologyIDs.Add(tech.ID);
            tech.IsResearched = true;

            ApplyEffects(player, tech);
            return true;
        }

        /// <summary>
        /// Star-rating penalty subtracted from a carrier's effective overall reputation for lagging on
        /// technology past its expected date (see GameTasks.CalculateRouteExecutions). AI airlines are
        /// exempt in v1. Capped at <see cref="MaxDrag"/>.
        /// </summary>
        public static double GetOutdatedTechDrag(Airline airline)
        {
            if (airline != GameData.Instance.UserData.Airline)
                return 0.0;

            int behind = OutdatedTechnologies(airline).Count();
            return Math.Min(MaxDrag, behind * DragPerTech);
        }

        /// <summary>Technologies that are available now, past their expected date, and not yet researched by this airline.</summary>
        public static IEnumerable<Technology> OutdatedTechnologies(Airline airline)
        {
            DateTime now = GameState.Instance.CurrentDate;
            return GameData.Instance.Technologies.Where(t =>
                t.ExpectedDate.HasValue
                && t.ExpectedDate.Value <= now
                && t.AvailableDate <= now
                && !airline.ResearchedTechnologyIDs.Contains(t.ID));
        }

        /// <summary>
        /// Re-points <see cref="Technology.IsResearched"/> (a convenience mirror) at the human player's
        /// researched set. Call after a load and after seeding a new game.
        /// </summary>
        internal static void SyncPlayerResearchMirror()
        {
            Airline player = GameData.Instance.UserData.Airline;
            if (player == null)
                return;

            foreach (Technology tech in GameData.Instance.Technologies)
                tech.IsResearched = player.ResearchedTechnologyIDs.Contains(tech.ID);
        }

        private static void ApplyEffects(Airline airline, Technology tech)
        {
            foreach (TechnologyEffect effect in tech.Effects)
            {
                switch (effect.Type)
                {
                    case TechnologyEffectType.UnlocksCabinClass:
                        if (effect.CabinClass.HasValue)
                            airline.UnlockedCabinClasses.Add(effect.CabinClass.Value);
                        break;

                    case TechnologyEffectType.Reputation:
                        airline.OverallReputation = new Rating(airline.OverallReputation.Value + effect.Amount);
                        break;

                    case TechnologyEffectType.ClassReputation:
                        if (effect.CabinClass.HasValue)
                            airline.SetReputation(effect.CabinClass.Value,
                                new Rating(airline.GetReputation(effect.CabinClass.Value).Value + effect.Amount));
                        break;
                }
            }
        }
    }
}
