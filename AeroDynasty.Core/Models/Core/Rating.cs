using System;

namespace AeroDynasty.Core.Models.Core
{
    /// <summary>
    /// A star rating, 1.0-5.0 in 0.1 increments (e.g. "4.9 stars"). Mirrors Price's shape (a single
    /// clamped/rounded backing value, notifying) - used for Airline.OverallReputation and its 4
    /// per-CabinClass reputations. Display (star glyphs) is a XAML-layer concern, not this type's -
    /// see RatingToStarsConverter.
    /// </summary>
    public class Rating : _BaseModel
    {
        public const double MinValue = 1.0;
        public const double MaxValue = 5.0;

        private double _value;
        public double Value
        {
            get => _value;
            set
            {
                double clamped = Math.Round(Math.Max(MinValue, Math.Min(MaxValue, value)), 1);

                if (_value != clamped)
                {
                    _value = clamped;
                    OnPropertyChanged(nameof(Value));
                }
            }
        }

        public Rating(double value)
        {
            Value = value;
        }

        public override string ToString()
        {
            return Value.ToString("0.0");
        }
    }
}
