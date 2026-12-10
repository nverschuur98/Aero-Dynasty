using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using System;

namespace AeroDynasty.Core.Models.TechnologyModels
{
    /// <summary>
    /// One airline's R&amp;D program: how much cash per month it pours into research, and the pool of
    /// research points that buys. <see cref="Technology"/> unlocks are paid for in points, never cash,
    /// so a windfall can't buy the whole tree at once. Every airline has one; a zero budget means it
    /// does not research. See AeroDynasty.AI/context/technology.md.
    /// </summary>
    public class ResearchProgram : _BaseModel
    {
        /// <summary>Research points per 1946 dollar of monthly budget. $60k/mo ≈ 300 pts/mo in 1946. Tunable.</summary>
        public const double PointsPerDollar = 0.005;

        private const double _baseBudgetMax = 250000; // in 1946 money

        /// <summary>
        /// Most an airline can spend per month today; also the end of the Research screen's slider.
        /// Follows inflation, rounded to the slider's $10,000 step.
        /// </summary>
        public static double BudgetMax =>
            Math.Round(_baseBudgetMax * GameData.Instance.GlobalModifiers.InflationIndex / 10000) * 10000;

        private Price _monthlyBudget = new Price(0);
        private double _researchPoints;

        /// <summary>
        /// Cash per month assigned to R&amp;D - a recurring company cost (shows on the Finance page).
        /// Held between zero and <see cref="BudgetMax"/>.
        /// </summary>
        public Price MonthlyBudget
        {
            get => _monthlyBudget;
            set
            {
                if (value.Amount < 0)
                    value = new Price(0);
                else if (value.Amount > BudgetMax)
                    value = new Price(BudgetMax);

                _monthlyBudget = value;
                OnPropertyChanged(nameof(MonthlyBudget));
            }
        }

        /// <summary>Unspent research points. Accrues monthly from <see cref="MonthlyBudget"/>; spent by unlocking technologies.</summary>
        public double ResearchPoints
        {
            get => _researchPoints;
            set
            {
                _researchPoints = value;
                OnPropertyChanged(nameof(ResearchPoints));
            }
        }

        /// <summary>
        /// Research points this budget yields in one month. The single money-to-points unit boundary.
        /// The budget is deflated first, so inflation does not make research cheaper.
        /// </summary>
        public double MonthlyPointYield() =>
            MonthlyBudget.Amount / GameData.Instance.GlobalModifiers.InflationIndex * PointsPerDollar;
    }
}
