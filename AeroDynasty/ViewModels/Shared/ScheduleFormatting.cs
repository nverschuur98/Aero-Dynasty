using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>
    /// Text formatting for flight times and weekdays shared by the route planner and the route page, so
    /// "3h 10m", "09:05 +1" and "Mon - Fri" always look the same wherever they show up.
    /// </summary>
    public static class ScheduleFormatting
    {
        /// <summary>"3h 10m", or "45m" under an hour.</summary>
        public static string Duration(TimeSpan duration)
        {
            int hours = (int)duration.TotalHours;
            return hours > 0 ? $"{hours}h {duration.Minutes:00}m" : $"{duration.Minutes}m";
        }

        /// <summary>
        /// A clock time from a TimeSpan that may be past 24:00: "09:05", or "00:50 +1" for the next day.
        /// </summary>
        public static string Clock(TimeSpan time)
        {
            string text = new TimeSpan(time.Hours, time.Minutes, 0).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            return time.TotalDays >= 1 ? text + " +1" : text;
        }

        public static string DayName(DayOfWeek day)
        {
            return CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(day);
        }

        /// <summary>
        /// "Mon - Fri", "Sat, Sun" or "Mon, Wed - Fri": consecutive runs of three or more days collapse
        /// to a range, shorter runs are listed. Weeks start on Monday.
        /// </summary>
        public static string Days(IEnumerable<DayOfWeek> days)
        {
            List<int> indexes = days.Select(d => ((int)d + 6) % 7).Distinct().OrderBy(index => index).ToList();
            DayOfWeek[] monday = { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };

            if (indexes.Count == 0)
                return string.Empty;

            if (indexes.Count == 7)
                return "Every day";

            List<string> parts = new List<string>();
            int i = 0;

            while (i < indexes.Count)
            {
                int j = i;
                while (j + 1 < indexes.Count && indexes[j + 1] == indexes[j] + 1)
                    j++;

                if (j - i >= 2)
                {
                    parts.Add(DayName(monday[indexes[i]]) + " - " + DayName(monday[indexes[j]]));
                }
                else
                {
                    for (int k = i; k <= j; k++)
                        parts.Add(DayName(monday[indexes[k]]));
                }

                i = j + 1;
            }

            return string.Join(", ", parts);
        }
    }
}
