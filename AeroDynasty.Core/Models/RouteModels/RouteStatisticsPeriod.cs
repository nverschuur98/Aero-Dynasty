using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.RouteModels
{
    /// <summary>
    /// One cabin class's own slice of a period's passenger/revenue/demand-capture numbers - see
    /// RouteStatisticsPeriod.ByClass. Everything here is exactly what the old, pre-multi-class
    /// RouteStatisticsPeriod tracked as flat top-level fields; it's just scoped per class now, with
    /// the top-level properties becoming sums across all 4 classes instead.
    /// </summary>
    public class ClassPeriodStats
    {
        public Price TicketIncome { get; set; } = new Price(0);
        public int Passengers { get; set; }
        public int AvailableSeats { get; set; }
        public double DemandMultiplierSum { get; set; }
        public int DemandMultiplierSampleCount { get; set; }

        /// <summary>Same meaning as RouteStatisticsPeriod.AverageDemandCapture, scoped to this one class.</summary>
        public double AverageDemandCapture => DemandMultiplierSampleCount > 0 ? (DemandMultiplierSum / DemandMultiplierSampleCount) * 100 : 0;
    }

    public class RouteStatisticsPeriod
    {
        public DateTime Date { get; set; }

        /// <summary>
        /// Always has all 4 CabinClass keys, pre-seeded to all-zero by the constructor - so a class
        /// with nothing recorded yet (not enabled, no seats, or just never captured any demand this
        /// period) is trivially zero rather than a missing entry callers need to guard against.
        /// </summary>
        public Dictionary<CabinClass, ClassPeriodStats> ByClass { get; } = new Dictionary<CabinClass, ClassPeriodStats>();

        // This period's costs (negative amounts), indexed by CostCategory. An array rather than a
        // dictionary: screens add these up while the simulation is still writing them, and enumerating
        // a dictionary that changes underneath throws.
        private readonly Price[] _costs = new Price[Enum.GetValues(typeof(CostCategory)).Length];

        // Financial properties
        public Price Balance
        {
            get
            {
                return TicketIncome + (AirlinerCosts + FuelCosts);
            }
        }

        /// <summary>
        /// Summed across every cabin class - see ByClass for the per-class breakdown. Costs aren't part
        /// of this: they are not tracked per class, since a flight's fuel burn doesn't depend on its
        /// cabin mix.
        /// </summary>
        public Price TicketIncome => new Price(ByClass.Values.Sum(c => c.TicketIncome.Amount));

        /// <summary>Every cost except fuel.</summary>
        public Price AirlinerCosts => new Price(_costs.Sum(c => c.Amount) - GetCost(CostCategory.Fuel).Amount);
        public Price FuelCosts => new Price(GetCost(CostCategory.Fuel).Amount);

        public Price GetCost(CostCategory category) => _costs[(int)category];
        public void AddCost(CostCategory category, Price amount) => _costs[(int)category] += amount;

        /// <summary>Adds every cost category of <paramref name="source"/> to this period.</summary>
        public void AddCosts(RouteStatisticsPeriod source)
        {
            foreach (CostCategory category in Enum.GetValues(typeof(CostCategory)))
                AddCost(category, source.GetCost(category));
        }

        /// <summary>
        /// Profit margin - Balance as a percentage of TicketIncome (the only revenue line so far).
        /// Zero-guarded, unlike FillingPercentage, since a route can easily have zero income in a
        /// period with no flights yet.
        /// </summary>
        public double Margin
        {
            get
            {
                return TicketIncome.Amount > 0 ? (Balance.Amount / TicketIncome.Amount) * 100 : 0;
            }
        }

        // Passenger properties - summed across every cabin class, see ByClass.
        public int Passengers => ByClass.Values.Sum(c => c.Passengers);
        public int AvailableSeats => ByClass.Values.Sum(c => c.AvailableSeats);
        public double FillingPercentage
        {
            get
            {
                return ((double)Passengers / (double)AvailableSeats) * 100;
            }
        }

        /// <summary>
        /// Filling percentage of one cabin only (passengers over seats in that cabin), NaN when the cabin
        /// had no seats in this period - same NaN convention as <see cref="FillingPercentage"/>.
        /// </summary>
        public double GetFillingPercentage(CabinClass cabinClass)
        {
            ClassPeriodStats stats = ByClass[cabinClass];
            return stats.AvailableSeats > 0 ? (double)stats.Passengers / stats.AvailableSeats * 100 : double.NaN;
        }

        // Demand-capture properties - tracks Route.GetDemandMultiplier (the price-elasticity factor,
        // independent of seat capacity) so it can be trended over time, distinct from
        // FillingPercentage which also reflects capacity constraints. Summed across every cabin class,
        // see ByClass - AverageDemandCapture ends up seat-weighted across classes as a result, same as
        // it was previously weighted across however many legs/samples contributed in a day.
        public double DemandMultiplierSum => ByClass.Values.Sum(c => c.DemandMultiplierSum);
        public int DemandMultiplierSampleCount => ByClass.Values.Sum(c => c.DemandMultiplierSampleCount);
        public double AverageDemandCapture
        {
            get
            {
                return DemandMultiplierSampleCount > 0 ? (DemandMultiplierSum / DemandMultiplierSampleCount) * 100 : 0;
            }
        }

        public RouteStatisticsPeriod(DateTime date)
        {
            Date = new DateTime(date.Year, date.Month, 1); // Always make sure the date is set at the first of the month

            for (int i = 0; i < _costs.Length; i++)
                _costs[i] = new Price(0);

            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                ByClass[cabinClass] = new ClassPeriodStats();
        }
    }
}
