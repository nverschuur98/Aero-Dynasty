using System;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// One block on a <see cref="WeekTimetable"/>: a stretch of time on one weekday. A plain data class
    /// (same shape as TrendSeries/BarSegment) so the timetable stays free of any game model - the
    /// consuming ViewModel turns whatever it schedules (flights, maintenance, ...) into these.
    /// A block may run past midnight; the timetable draws the remainder on the next day (and wraps
    /// Sunday back to Monday), so callers never have to split anything themselves.
    /// </summary>
    public class TimetableItem
    {
        public DayOfWeek Day { get; set; }

        /// <summary>Minutes after midnight on <see cref="Day"/> (0 to 1439).</summary>
        public double StartMinutes { get; set; }

        public double DurationMinutes { get; set; }

        /// <summary>Drawn inside the block when it is big enough, e.g. "06:00 EGCR 84%".</summary>
        public string Text { get; set; }

        public Brush Fill { get; set; }

        /// <summary>Outline colour. Null = no outline (a ghost block falls back to the app accent).</summary>
        public Brush Stroke { get; set; }

        /// <summary>A block that is proposed, not real yet: drawn with a dashed outline and a lighter look.</summary>
        public bool IsGhost { get; set; }

        public string ToolTipText { get; set; }
    }
}
