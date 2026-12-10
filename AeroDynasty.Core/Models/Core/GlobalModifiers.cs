using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.Core
{
    public class GlobalModifiers : _BaseModel
    {
        // Private vars
        /// <summary>A litre of fuel costs a few cents in the early years, so cents are too coarse.</summary>
        private const int _fuelPriceDecimals = 4;

        private Price _currentFuelPrice;
        private double _currentGlobalPassengers;

        // Public vars
        public Price CurrentFuelPrice
        {
            get => _currentFuelPrice;
            set
            {
                _currentFuelPrice = value;
                OnPropertyChanged(nameof(CurrentFuelPrice));
            }
        }
        public double CurrentGlobalPassengers
        {
            get => _currentGlobalPassengers;
            set
            {
                _currentGlobalPassengers = value;
                OnPropertyChanged(nameof(CurrentGlobalPassengers));
            }
        }

        /// <summary>The year whose money every amount in the data files is written in: price level 1.0.</summary>
        public const int PriceBaseYear = 1946;

        private double _inflationIndex = 1.0;
        /// <summary>
        /// Price level relative to <see cref="PriceBaseYear"/>, whatever year the game started: New Game
        /// seeds it with <see cref="GetPriceLevel"/> and it then compounds by each year's inflation rate
        /// every January (see GameTasks.CalculateInflation). Restored from the save, never reset.
        /// Route.GetTargetTicketPrice scales by this so advisory fares keep
        /// pace with inflation for everyone; the "inflation_indexed_pricing" tech does the same for the
        /// player's actual set prices.
        /// </summary>
        public double InflationIndex
        {
            get => _inflationIndex;
            set
            {
                _inflationIndex = value;
                OnPropertyChanged(nameof(InflationIndex));
            }
        }

        /// <summary>A new fuel price, with the precision <see cref="CurrentFuelPrice"/> needs.</summary>
        public static Price CreateFuelPrice(double amount) => new Price(amount, Currency.Default, _fuelPriceDecimals);

        // Maps
        public Dictionary<int, double> FuelPriceMap { get; set; }
        public Dictionary<int, double> GlobalPassengersMap { get; set; }

        // Constructor
        public GlobalModifiers()
        {
            
        }

        // Private funcs
        private static class SharedRandom
        {
            public static readonly Random Instance = new Random();
        }

        // Public funcs
        public void UpdateFuelPrice(int year)
        {
            // Retrieve relevant price boundries
            double currentYearPrice = this.FuelPriceMap.TryGetValue(year, out double cyp) ? cyp : 0.0;
            double lastYearPrice = this.FuelPriceMap.TryGetValue(year - 1, out double lyp) ? lyp : currentYearPrice;
            double nextYearPrice = this.FuelPriceMap.TryGetValue(year + 1, out double nyp) ? nyp : currentYearPrice;

            // pre compute min and max boundries
            double min = Math.Min(lastYearPrice, nextYearPrice);
            double max = Math.Max(lastYearPrice, nextYearPrice);

            // Add overshoot if difference is small
            double difference = max - min;

            if (difference < 0.1)
            {
                min = Math.Max(0, min - 0.05);
                max += 0.05;
            }

            // Apply a amoothing factor
            const double smoothingFactor = 0.15;

            // Calculate new price - nudges the CURRENT price toward a freshly-sampled random target
            // within this year's band, not away from it. Using currentYearPrice (a fixed per-year
            // anchor) instead of this.CurrentFuelPrice.Amount here was the bug: since the delta wasn't
            // computed relative to the actual current price, nothing ever pulled it back once it
            // drifted - this task runs daily, so even a small unclamped bias compounded into fuel
            // prices reaching multiple dollars by the 1950s when the whole game's range is meant to
            // stay within roughly 0.04-2.55. Clamping to [min, max] below is a second, independent
            // safety net against drift, regardless of how the target is computed above.
            double randomPrice = min + (SharedRandom.Instance.NextDouble() * (max - min));
            double newFuelPrice = this.CurrentFuelPrice.Amount + (randomPrice - this.CurrentFuelPrice.Amount) * smoothingFactor;
            newFuelPrice = Math.Min(max, Math.Max(min, newFuelPrice));

            this.CurrentFuelPrice.Amount = newFuelPrice;
        }

        public void UpdateGlobalPassengers(int year)
        {
            // Retrieve relevant year boundries
            double currentYearPassengers = this.GlobalPassengersMap.TryGetValue(year, out double cgp) ? cgp : 0.0;
            double lastYearPassengers = this.GlobalPassengersMap.TryGetValue(year - 1, out double lgp) ? lgp : currentYearPassengers;
            double nextYearPassengers = this.GlobalPassengersMap.TryGetValue(year + 1, out double ngp) ? ngp : currentYearPassengers;

            // pre compute min and max boundries
            double min = Math.Min(lastYearPassengers, nextYearPassengers);
            double max = Math.Max(lastYearPassengers, nextYearPassengers);

            // Apple a smoothing factor
            const double smoothingFactor = 0.15;

            // Calculate new global passengers - same fix as UpdateFuelPrice above (nudge toward the
            // random target relative to the actual current value, then clamp to [min, max] as a
            // second safety net) for the identical unbounded-drift bug.
            double randomPassengers = min + (SharedRandom.Instance.NextDouble() * (max - min));
            double newGlobalPassengers = this.CurrentGlobalPassengers + (randomPassengers - this.CurrentGlobalPassengers) * smoothingFactor;
            newGlobalPassengers = Math.Min(max, Math.Max(min, newGlobalPassengers));

            this.CurrentGlobalPassengers = Math.Round(newGlobalPassengers, 2);
        }

        /// <summary>
        /// The price level of <paramref name="year"/>: the compounded rates of every year after
        /// <see cref="PriceBaseYear"/> up to and including it (1.0 for the base year or earlier). The same
        /// steps <see cref="ApplyInflation"/> takes in play, so a late start and a played-through game agree.
        /// A year without a rate is skipped.
        /// </summary>
        public static double GetPriceLevel(IReadOnlyDictionary<int, double> annualRatesPercent, int year)
        {
            double level = 1.0;

            for (int y = PriceBaseYear + 1; y <= year; y++)
            {
                if (annualRatesPercent.TryGetValue(y, out double rate))
                    level *= 1.0 + rate / 100.0;
            }

            return level;
        }

        /// <summary>Compounds <see cref="InflationIndex"/> by one year's inflation rate (a percentage, e.g. 3.5).</summary>
        public void ApplyInflation(double annualRatePercent)
        {
            InflationIndex *= 1.0 + annualRatePercent / 100.0;
        }
    }
}
