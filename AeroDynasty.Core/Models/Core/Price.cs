using System;
using System.ComponentModel;

namespace AeroDynasty.Core.Models.Core
{
    public class Price : _BaseModel
    {
        /// <summary>The decimals of an amount of money: whole cents.</summary>
        private const int _moneyDecimals = 2;

        private double _amount;
        public double Amount
        {
            get => _amount;
            set
            {
                if (_amount != value)
                {
                    _amount = Math.Round(value, Decimals);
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

        /// <summary>
        /// How many decimals <see cref="Amount"/> keeps. Cents, except for a price per unit too small
        /// for them (fuel per litre). The operators always give back cents: their results are money.
        /// </summary>
        public int Decimals { get; }

        public Price(double amount) : this(amount, Currency.Default)
        {
        }

        public Price(double amount, Currency currency, int decimals = _moneyDecimals)
        {
            Currency = currency ?? Currency.Default;
            Decimals = decimals; // Before Amount, which rounds to it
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
            return Currency.Format(Amount, Decimals);
        }
        #endregion
    }
}
