using System;
using System.Globalization;

namespace AeroDynasty.Core.Models.Core
{
    /// <summary>
    /// A currency a <see cref="Price"/> can be expressed in. Today there is exactly one, US dollars
    /// (<see cref="Default"/>), used by every Price - matching what the app has always shown, since
    /// App.xaml.cs forces the en-US culture. It exists as its own type now so that the planned
    /// per-country currencies with exchange rates that change over time have an obvious home: a
    /// country will own a Currency, an exchange-rate table will map one Currency to another, and Price's
    /// operators (which currently just carry the left operand's Currency through) are where a mismatch
    /// would convert. None of that exists yet - do not add conversion logic here until it is designed.
    /// </summary>
    public class Currency
    {
        /// <summary>US dollars - the one currency in the game for now.</summary>
        public static readonly Currency Usd = new Currency("USD", "$", "US Dollar");

        /// <summary>The currency a Price gets when none is given. Static for now, per-country later.</summary>
        public static Currency Default => Usd;

        /// <summary>ISO 4217 code, e.g. "USD".</summary>
        public string Code { get; }

        /// <summary>Display symbol, e.g. "$".</summary>
        public string Symbol { get; }

        public string Name { get; }

        public Currency(string code, string symbol, string name)
        {
            Code = code;
            Symbol = symbol;
            Name = name;
        }

        /// <summary>
        /// Formats an amount the way Price.ToString always has (the current culture's currency format,
        /// including its negative-number style), but with this currency's own symbol swapped in rather
        /// than whatever the culture happens to use. With the en-US culture and USD the output is
        /// identical to the old <c>amount.ToString("C2")</c>.
        /// </summary>
        public string Format(double amount, int decimals = 2)
        {
            NumberFormatInfo format = (NumberFormatInfo)CultureInfo.CurrentCulture.NumberFormat.Clone();
            format.CurrencySymbol = Symbol;
            return amount.ToString("C" + decimals, format);
        }

        /// <summary>
        /// Whole units, no cents: "$137,382" / "($106,000)". For tables, where cents are noise (the
        /// exact amount belongs in a tooltip, via <see cref="Format"/>).
        /// </summary>
        public string FormatWhole(double amount) => Format(amount, 0);

        /// <summary>
        /// A short form for narrow columns: "$137K", "$26.5K", "$1.53M", negatives in brackets like
        /// <see cref="Format"/> ("($106K)"). Under a thousand it is whole units.
        /// </summary>
        public string FormatCompact(double amount)
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            double abs = Math.Abs(amount);
            string body;

            if (abs >= 1000000)
                body = (abs / 1000000).ToString("0.00", culture) + "M";
            else if (abs >= 100000)
                body = (abs / 1000).ToString("0", culture) + "K";
            else if (abs >= 1000)
                body = (abs / 1000).ToString("0.0", culture) + "K";
            else
                body = abs.ToString("0", culture);

            string text = Symbol + body;
            return amount < 0 ? "(" + text + ")" : text;
        }

        public override string ToString() => Code;
    }
}
