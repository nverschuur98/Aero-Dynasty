using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Models.TechnologyModels;
using AeroDynasty.Core.Services;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// The research subsystem: monthly research-point accrual + budget charge, the unlock action,
    /// effect application, and the "outdated technology" reputation drag. Registered as a monthly task
    /// by <see cref="GameData"/>.RegisterGameTasks. Every airline plays by the same rules: it spends on
    /// research through <see cref="ResearchProgram.MonthlyBudget"/> (zero = does not research) and
    /// unlocks with <see cref="Research"/>. Static - mirrors <see cref="GameTasks"/>' task-method style;
    /// it holds no state, everything lives on <see cref="Airline"/>.
    /// See AeroDynasty.AI/context/technology.md.
    ///
    /// Public (not internal like GameTasks) because the Research screen and, later, competitor airlines
    /// drive it. Same contract as the classes in Services: a Check changes nothing, the action does
    /// everything or nothing, and actions are called from the UI thread only.
    /// </summary>
    public static class ResearchManager
    {
        private const double DragPerTech = 0.1;
        private const double MaxDrag = 1.0;
        private const string InflationTechId = "inflation_indexed_pricing";

        /// <summary>Monthly, for every airline: accrue points from the budget and charge it as a company cost.</summary>
        internal static async Task ProcessMonthly()
        {
            DateTime now = GameState.Instance.CurrentDate;
            DateTime monthStart = new DateTime(now.Year, now.Month, 1);

            foreach (Airline airline in GameData.Instance.Airlines)
            {
                // An airline that does not research gets no points, no charge and no cost history.
                if (airline.Research.MonthlyBudget.Amount > 0)
                {
                    airline.Research.ResearchPoints += airline.Research.MonthlyPointYield();

                    Price charge = airline.Research.MonthlyBudget * -1;
                    airline.addCash(charge);
                    airline.Finances[AirlineFinances.ResearchCosts].Add(monthStart, charge.Amount);
                }

                if (now.Month == 1)
                    ApplyInflationIndexing(airline, now.Year);
            }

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

        /// <summary>Where this technology stands for this airline. Available says nothing about points.</summary>
        public static TechnologyState GetState(Airline airline, Technology tech)
        {
            if (airline.ResearchedTechnologyIDs.Contains(tech.ID))
                return TechnologyState.Researched;

            bool open = GameState.Instance.CurrentDate >= tech.AvailableDate
                && tech.RequiredTechnologyIDs.All(id => airline.ResearchedTechnologyIDs.Contains(id));

            return open ? TechnologyState.Available : TechnologyState.Locked;
        }

        /// <summary>What this airline could research next, whether or not it has the points yet.</summary>
        public static IReadOnlyList<Technology> GetAvailableTechnologies(Airline airline)
        {
            return GameData.Instance.Technologies
                .Where(t => GetState(airline, t) == TechnologyState.Available)
                .ToList();
        }

        /// <summary>Why this airline cannot research the technology now, or null when it can.</summary>
        public static string CheckResearch(Airline airline, Technology tech)
        {
            if (airline == null || tech == null)
                return "There is nothing to research.";

            if (airline.ResearchedTechnologyIDs.Contains(tech.ID))
                return $"{tech.Name} is already researched.";

            if (GameState.Instance.CurrentDate < tech.AvailableDate)
                return $"{tech.Name} is not available before {tech.AvailableDate.Year}.";

            if (!tech.RequiredTechnologyIDs.All(id => airline.ResearchedTechnologyIDs.Contains(id)))
                return $"{tech.Name} needs other technology first.";

            if (airline.Research.ResearchPoints < tech.ResearchCost)
                return $"{tech.Name} needs {tech.ResearchCost:N0} research points.";

            return null;
        }

        /// <summary>Spends the points, records the technology and applies its effects.</summary>
        public static OperationResult Research(Airline airline, Technology tech)
        {
            string problem = CheckResearch(airline, tech);
            if (problem != null)
                return OperationResult.Fail(problem);

            airline.Research.ResearchPoints -= tech.ResearchCost;
            airline.ResearchedTechnologyIDs.Add(tech.ID);

            ApplyEffects(airline, tech);
            return OperationResult.Ok();
        }

        /// <summary>
        /// Star-rating penalty subtracted from a carrier's effective overall reputation for lagging on
        /// technology past its expected date (see GameTasks.CalculateRouteExecutions). Applies to every
        /// airline, so not researching has a price. Capped at <see cref="MaxDrag"/>.
        /// </summary>
        public static double GetOutdatedTechDrag(Airline airline)
        {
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
