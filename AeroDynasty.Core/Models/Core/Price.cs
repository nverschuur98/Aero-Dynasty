using System;
using System.ComponentModel;

namespace AeroDynasty.Core.Models.Core
{
    public class Price : _BaseModel
    {
        private double _amount;
        public double Amount
        {
            get => _amount;
            set
            {
                if (_amount != value)
                {
                    _amount = Math.Round(value, 2);
                    OnPropertyChanged(nameof(Amount));
                }
            }
        }

        /// <summary>
        /// What this amount is denominated in. Always <see cref="Core.Currency.Default"/> (USD) today.
        /// Not persisted yet (saves only store the number), which is fine while there is one currency;
        /// it has to be saved the moment a second one exists.
        /// </summary>
        public Currency Currency { get; }

        public Price(double amount) : this(amount, Currency.Default)
        {
        }

        public Price(double amount, Currency currency)
        {
            Currency = currency ?? Currency.Default;
            Amount = amount;
        }

        public void calcInflation(double percentage)
        {
            Amount = Amount * ((100 + percentage) / 100.0);
        }

        #region Operator Overloads
        // Every operator carries the left (or only) Price operand's Currency through. With a single
        // currency that is trivially right; once exchange rates exist, a Price + Price with differing
        // currencies is the place that has to convert one side first.
        public static Price operator +(Price p1, Price p2)
        {
            return new Price(p1.Amount + p2.Amount, p1.Currency);
        }
        public static Price operator +(Price p, double d)
        {
            return new Price(p.Amount + d, p.Currency);
        }
        public static Price operator +(double d, Price p)
        {
            return new Price(p.Amount + d, p.Currency);
        }
        public static Price operator -(Price p1, Price p2)
        {
            return new Price(p1.Amount - p2.Amount, p1.Currency);
        }
        public static Price operator *(Price p1, Price p2)
        {
            return new Price(p1.Amount * p2.Amount, p1.Currency);
        }
        public static Price operator *(Price p, double d)
        {
            return new Price(p.Amount * d, p.Currency);
        }
        public static Price operator *(double d, Price p)
        {
            return new Price(p.Amount * d, p.Currency);
        }
        public static Price operator *(Price p, int i)
        {
            return new Price(p.Amount * i, p.Currency);
        }
        public static Price operator *(int i, Price p)
        {
            return new Price(p.Amount * i, p.Currency);
        }
        public static bool operator <=(Price p1, Price p2)
        {
            return p1.Amount <= p2.Amount;
        }
        public static bool operator >=(Price p1, Price p2)
        {
            return p1.Amount >= p2.Amount;
        }
        public static bool operator ==(Price p1, Price p2)
        {
            if (p1 is null && p2 is null) return true;
            if (p1 is null || p2 is null) return false;
            return p1.Amount == p2.Amount;
        }
        public static bool operator !=(Price p1, Price p2)
        {
            return !(p1 == p2);
        }

        // Equals follows ==: two prices are equal when their amounts are. Amount is mutable, so don't
        // use a Price as a dictionary key or hash set member.
        public override bool Equals(object obj)
        {
            return obj is Price other && this == other;
        }

        public override int GetHashCode()
        {
            return Amount.GetHashCode();
        }

        public override string ToString()
        {
            return Currency.Format(Amount);
        }
        #endregion
    }
}
