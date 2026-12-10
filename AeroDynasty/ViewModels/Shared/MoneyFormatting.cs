using AeroDynasty.Core.Models.Core;
using System;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>
    /// Compact money text for tight spots like a table column or a summary card: "+$142k", "-$28k", "$950".
    /// Uses the default currency's symbol (the same place Price.ToString gets it from), so it follows
    /// whatever currency the game eventually uses.
    /// </summary>
    public static class MoneyFormatting
    {
        /// <summary>
        /// "$142k" style. <paramref name="withSign"/> adds an explicit "+" for positive amounts (a negative
        /// amount always shows "-"), for balances where the direction matters at a glance.
        /// </summary>
        public static string Compact(double amount, bool withSign = false)
        {
            string symbol = Currency.Default.Symbol;
            string sign = amount < 0 ? "-" : (withSign ? "+" : string.Empty);
            double magnitude = Math.Abs(amount);

            if (magnitude >= 1000000)
                return $"{sign}{symbol}{magnitude / 1000000:0.0}M";

            if (magnitude >= 1000)
                return $"{sign}{symbol}{magnitude / 1000:0}k";

            return $"{sign}{symbol}{magnitude:0}";
        }
    }
}
