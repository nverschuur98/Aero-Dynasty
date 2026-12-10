using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.WPF.Views.RouteViews
{
    /// <summary>
    /// Shared "nice round number" axis-bound rule for chart controls in this app: round the max UP,
    /// and the min DOWN, to the next multiple of 10% of that value's own order of magnitude - e.g.
    /// 1190 -> 1200, 16800 -> 17000, -53 -> -60. Percentage series pin to a 0-100 baseline unless the
    /// actual data goes outside that range, in which case the same rounding rule takes over instead.
    /// </summary>
    public static class ChartAxisScaling
    {
        public static (double Min, double Max) GetBounds(IEnumerable<double> values, bool isPercentage)
        {
            List<double> list = values?.Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).ToList() ?? new List<double>();

            if (list.Count == 0)
                return (0, isPercentage ? 100 : 0);

            double actualMin = list.Min();
            double actualMax = list.Max();

            double min = isPercentage && actualMin >= 0 ? 0 : RoundToStep(actualMin, roundUp: false);
            double max = isPercentage && actualMax <= 100 ? 100 : RoundToStep(actualMax, roundUp: true);

            // Guard against a degenerate zero-height axis (e.g. every value identical) - give it a
            // small, symmetric span instead of a divide-by-zero later during normalization.
            if (Math.Abs(max - min) < 1e-9)
            {
                max += 1;
                min -= 1;
            }

            return (min, max);
        }

        private static double RoundToStep(double value, bool roundUp)
        {
            if (Math.Abs(value) < 1e-9)
                return 0;

            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(Math.Abs(value))));
            double step = magnitude / 10.0;
            double scaled = value / step;

            double rounded = roundUp ? Math.Ceiling(scaled) : Math.Floor(scaled);
            return rounded * step;
        }
    }
}
