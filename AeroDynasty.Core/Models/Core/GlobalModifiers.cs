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

            // Calculate new price
            double randomPrice = min + (SharedRandom.Instance.NextDouble() * (max - min));
            double newFuelPrice = this.CurrentFuelPrice.Amount + (randomPrice - currentYearPrice) * smoothingFactor;

            this.CurrentFuelPrice.Amount = Math.Round(newFuelPrice, 4);
        }
    }
}
