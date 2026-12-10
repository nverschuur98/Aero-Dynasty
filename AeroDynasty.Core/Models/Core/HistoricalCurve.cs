using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Models.Core
{
    /// <summary>
    /// How the real price of one cost moved through history: a few (year, multiplier) points, 1.0 being
    /// the 1946 level. Linear between two points and flat before the first and after the last. Inflation
    /// is not in here - it comes from <see cref="GlobalModifiers.InflationIndex"/>.
    /// </summary>
    public class HistoricalCurve
    {
        private readonly List<KeyValuePair<int, double>> _points;

        public HistoricalCurve(IEnumerable<KeyValuePair<int, double>> points)
        {
            _points = points.OrderBy(p => p.Key).ToList();
        }

        /// <summary>
        /// The multiplier for the year of <paramref name="date"/>. It steps once a year, so a charge that
        /// starts in 1971 is not partly there during 1970. 1.0 for a curve without points.
        /// </summary>
        public double At(DateTime date)
        {
            if (_points.Count == 0)
                return 1.0;

            int year = date.Year;

            if (year <= _points[0].Key)
                return _points[0].Value;

            for (int i = 1; i < _points.Count; i++)
            {
                KeyValuePair<int, double> next = _points[i];

                if (year > next.Key)
                    continue;

                KeyValuePair<int, double> previous = _points[i - 1];
                double share = (double)(year - previous.Key) / (next.Key - previous.Key);

                return previous.Value + (next.Value - previous.Value) * share;
            }

            return _points[_points.Count - 1].Value;
        }
    }
}
