using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// A Monday-to-Sunday timetable of <see cref="TimetableItem"/> blocks.
    /// <see cref="Orientation"/> chooses the layout: Horizontal = one row per day with the hours running
    /// left to right (compact, good for previewing one airliner's week); Vertical = one column per day
    /// with the hours running top to bottom (a calendar, good for a whole route's flights).
    /// Blocks that cross midnight are split onto the next day automatically, and a block that runs off
    /// the end of Sunday wraps to Monday. Blocks that overlap in time on the same day (two aircraft
    /// flying the same route at the same time) are laid out side by side, calendar style, sharing the
    /// day's cell: a Vertical day column keeps its width, a Horizontal day row keeps its height.
    /// </summary>
    public partial class WeekTimetable : UserControl
    {
        // Layout constants (device-independent pixels)
        private const double LabelSize = 44;           // day labels (horizontal) / hour labels (vertical)
        private const double HorizontalHeader = 18;    // hour axis row
        private const double VerticalHeader = 38;      // day name + caption row
        private const double BottomMargin = 10;        // room under the last hour line so its label is not clipped
        private const double LaneGap = 2;              // gap between side-by-side (overlapping) blocks
        private const double OverlapTolerance = 0.001; // minutes; back-to-back blocks must not count as overlapping through rounding noise

        private static readonly DayOfWeek[] _days =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        public static readonly DependencyProperty ItemsProperty =
            DependencyProperty.Register(nameof(Items), typeof(IEnumerable<TimetableItem>), typeof(WeekTimetable),
                new PropertyMetadata(null, OnChanged));

        public static readonly DependencyProperty OrientationProperty =
            DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(WeekTimetable),
                new PropertyMetadata(Orientation.Horizontal, OnChanged));

        /// <summary>First hour shown (inclusive), 0 to 23.</summary>
        public static readonly DependencyProperty FirstHourProperty =
            DependencyProperty.Register(nameof(FirstHour), typeof(int), typeof(WeekTimetable),
                new PropertyMetadata(0, OnChanged));

        /// <summary>Last hour shown (exclusive), 1 to 24.</summary>
        public static readonly DependencyProperty LastHourProperty =
            DependencyProperty.Register(nameof(LastHour), typeof(int), typeof(WeekTimetable),
                new PropertyMetadata(24, OnChanged));

        /// <summary>Row height (Horizontal) or height of one hour (Vertical).</summary>
        public static readonly DependencyProperty CellSizeProperty =
            DependencyProperty.Register(nameof(CellSize), typeof(double), typeof(WeekTimetable),
                new PropertyMetadata(26.0, OnChanged));

        /// <summary>Optional small line under each day's name (Vertical only), e.g. "10 flights".</summary>
        public static readonly DependencyProperty DayCaptionsProperty =
            DependencyProperty.Register(nameof(DayCaptions), typeof(IDictionary<DayOfWeek, string>), typeof(WeekTimetable),
                new PropertyMetadata(null, OnChanged));

        public IEnumerable<TimetableItem> Items
        {
            get => (IEnumerable<TimetableItem>)GetValue(ItemsProperty);
            set => SetValue(ItemsProperty, value);
        }

        public Orientation Orientation
        {
            get => (Orientation)GetValue(OrientationProperty);
            set => SetValue(OrientationProperty, value);
        }

        public int FirstHour
        {
            get => (int)GetValue(FirstHourProperty);
            set => SetValue(FirstHourProperty, value);
        }

        public int LastHour
        {
            get => (int)GetValue(LastHourProperty);
            set => SetValue(LastHourProperty, value);
        }

        public double CellSize
        {
            get => (double)GetValue(CellSizeProperty);
            set => SetValue(CellSizeProperty, value);
        }

        public IDictionary<DayOfWeek, string> DayCaptions
        {
            get => (IDictionary<DayOfWeek, string>)GetValue(DayCaptionsProperty);
            set => SetValue(DayCaptionsProperty, value);
        }

        public WeekTimetable()
        {
            InitializeComponent();
            Redraw();
        }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as WeekTimetable)?.Redraw();
        }

        private void Plot_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Redraw();
        }

        // ---- drawing ----

        private int Hours => Math.Max(1, Math.Min(24, LastHour) - Math.Max(0, FirstHour));

        private void Redraw()
        {
            if (Plot == null)
                return;

            bool horizontal = Orientation == Orientation.Horizontal;
            Plot.Height = horizontal
                ? HorizontalHeader + _days.Length * CellSize
                : VerticalHeader + Hours * CellSize + BottomMargin;

            Plot.Children.Clear();

            double width = Plot.ActualWidth;
            if (width <= LabelSize + 10)
                return;

            Brush text = TryFindResource("LightAccentBrush") as Brush ?? Brushes.White;
            Brush line = TryFindResource("ControlBorderBrush") as Brush ?? Brushes.Gray;
            Brush wash = TryFindResource("LightTransparentBackgroundBrush") as Brush ?? Brushes.Transparent;

            if (horizontal)
                DrawHorizontal(width, text, line, wash);
            else
                DrawVertical(width, text, line, wash);
        }

        private string DayName(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(day);

        private TextBlock MakeLabel(string content, Brush brush, double size, FontWeight weight, double opacity)
        {
            return new TextBlock
            {
                Text = content,
                Foreground = brush,
                FontFamily = new FontFamily("Montserrat"),
                FontSize = size,
                FontWeight = weight,
                Opacity = opacity
            };
        }

        private void Add(UIElement element, double left, double top)
        {
            Canvas.SetLeft(element, left);
            Canvas.SetTop(element, top);
            Plot.Children.Add(element);
        }

        private void DrawHorizontal(double width, Brush text, Brush line, Brush wash)
        {
            double plotWidth = width - LabelSize;
            double minutes = Hours * 60.0;
            double firstMinute = Math.Max(0, FirstHour) * 60.0;

            // Hour axis: a label every two hours, a faint line every hour.
            for (int h = FirstHour; h <= Math.Min(24, LastHour); h++)
            {
                double x = LabelSize + (h * 60.0 - firstMinute) / minutes * plotWidth;
                Add(new Line { X1 = 0, X2 = 0, Y1 = 0, Y2 = _days.Length * CellSize, Stroke = line, StrokeThickness = 1, Opacity = 0.35 },
                    x, HorizontalHeader);

                if ((h - FirstHour) % 2 == 0 && h < 24)
                {
                    TextBlock label = MakeLabel(h.ToString("00"), text, 9, FontWeights.Normal, 0.5);
                    Add(label, x - 6, 1);
                }
            }

            for (int i = 0; i < _days.Length; i++)
            {
                double top = HorizontalHeader + i * CellSize;

                Add(new Rectangle { Width = plotWidth, Height = CellSize - 2, Fill = wash, Opacity = 0.5 }, LabelSize, top + 1);
                Add(MakeLabel(DayName(_days[i]), text, 10, FontWeights.SemiBold, 0.6), 0, top + (CellSize - 14) / 2);
            }

            foreach (Part part in BuildParts(firstMinute, minutes))
            {
                double x = LabelSize + (part.Start - firstMinute) / minutes * plotWidth;
                double w = (part.End - part.Start) / minutes * plotWidth;

                // The day row keeps its height: blocks that overlap in time split it into lanes.
                LanePlacement(part, CellSize - 4, out double offset, out double laneHeight);
                double y = HorizontalHeader + part.DayIndex * CellSize + 2 + offset;

                Add(Block(part.Item, w, laneHeight), x, y);
            }
        }

        private void DrawVertical(double width, Brush text, Brush line, Brush wash)
        {
            double columnWidth = (width - LabelSize) / _days.Length;
            double firstMinute = Math.Max(0, FirstHour) * 60.0;
            double hours = Hours;

            for (int h = FirstHour; h <= Math.Min(24, LastHour); h++)
            {
                double y = VerticalHeader + (h - FirstHour) * CellSize;
                Add(new Line { X1 = 0, X2 = width - LabelSize, Y1 = 0, Y2 = 0, Stroke = line, StrokeThickness = 1, Opacity = 0.35 }, LabelSize, y);

                if ((h - FirstHour) % 2 == 0 && h < 24)
                    Add(MakeLabel(h.ToString("00") + ":00", text, 9, FontWeights.Normal, 0.5), 0, y - 6);
            }

            for (int i = 0; i < _days.Length; i++)
            {
                double left = LabelSize + i * columnWidth;

                Add(new Rectangle { Width = Math.Max(0, columnWidth - 2), Height = hours * CellSize, Fill = wash, Opacity = 0.5 },
                    left + 1, VerticalHeader);

                TextBlock name = MakeLabel(DayName(_days[i]), text, 12, FontWeights.SemiBold, 0.9);
                name.Width = columnWidth;
                name.TextAlignment = TextAlignment.Center;
                Add(name, left, 2);

                if (DayCaptions != null && DayCaptions.TryGetValue(_days[i], out string caption) && !string.IsNullOrEmpty(caption))
                {
                    TextBlock sub = MakeLabel(caption, text, 10, FontWeights.Normal, 0.5);
                    sub.Width = columnWidth;
                    sub.TextAlignment = TextAlignment.Center;
                    Add(sub, left, 20);
                }
            }

            foreach (Part part in BuildParts(firstMinute, hours * 60.0))
            {
                double y = VerticalHeader + (part.Start - firstMinute) / 60.0 * CellSize;
                double h = (part.End - part.Start) / 60.0 * CellSize - 1;

                // The day column keeps its width: blocks that overlap in time (two aircraft flying the
                // route at the same time) sit side by side in lanes instead of painting over each other.
                LanePlacement(part, Math.Max(2, columnWidth - 6), out double offset, out double laneWidth);
                double x = LabelSize + part.DayIndex * columnWidth + 3 + offset;

                Add(Block(part.Item, laneWidth, Math.Max(2, h)), x, y);
            }
        }

        /// <summary>
        /// One day's slice of one item, already clipped to the visible hours, plus the lane it was given
        /// when blocks overlap (see <see cref="AssignLanes"/>).
        /// </summary>
        private class Part
        {
            public int DayIndex { get; set; }
            public double Start { get; set; }     // minutes after midnight
            public double End { get; set; }
            public TimetableItem Item { get; set; }
            public int Lane { get; set; }         // 0-based, within its overlap group
            public int Lanes { get; set; } = 1;   // how many lanes that group is split into
        }

        /// <summary>
        /// Turns each item into one or two parts: a block that runs past midnight gets a second part at
        /// the start of the following day, and the day after Sunday is Monday.
        /// </summary>
        private IEnumerable<Part> Split()
        {
            foreach (TimetableItem item in (Items ?? Enumerable.Empty<TimetableItem>()).Where(i => i != null))
            {
                int dayIndex = Array.IndexOf(_days, item.Day);
                if (dayIndex < 0)
                    continue;

                double start = item.StartMinutes;
                double end = start + item.DurationMinutes;

                yield return new Part { DayIndex = dayIndex, Start = start, End = Math.Min(end, 1440.0), Item = item };

                if (end > 1440.0)
                    yield return new Part { DayIndex = (dayIndex + 1) % _days.Length, Start = 0.0, End = end - 1440.0, Item = item };
            }
        }

        /// <summary>
        /// Everything that gets drawn: the split parts clipped to the visible hours, each given a lane so
        /// blocks that overlap in time share their day's cell instead of painting over each other.
        /// </summary>
        private List<Part> BuildParts(double firstMinute, double visibleMinutes)
        {
            List<Part> parts = new List<Part>();

            foreach (Part part in Split())
            {
                part.Start = Math.Max(part.Start, firstMinute);
                part.End = Math.Min(part.End, firstMinute + visibleMinutes);

                if (part.End > part.Start)
                    parts.Add(part);
            }

            foreach (IGrouping<int, Part> day in parts.GroupBy(p => p.DayIndex))
                AssignLanes(day);

            return parts;
        }

        /// <summary>
        /// Calendar-style overlap layout for one day. Blocks that overlap in time go side by side, each
        /// taking an equal share of the day's cell. A chain of overlaps (A overlaps B, B overlaps C) forms
        /// one group with one shared lane count, so its blocks line up; a block that overlaps nothing keeps
        /// the whole cell. Same start: the longer block first, then the order the items were given in.
        /// </summary>
        private static void AssignLanes(IEnumerable<Part> day)
        {
            List<double> laneEnds = new List<double>();   // when each lane of the current group frees up
            List<Part> group = new List<Part>();
            double groupEnd = double.NegativeInfinity;

            foreach (Part part in day.OrderBy(p => p.Start).ThenByDescending(p => p.End))
            {
                // Nothing in the current group is still running when this block starts: that group is complete.
                if (group.Count > 0 && part.Start >= groupEnd - OverlapTolerance)
                {
                    SetLanes(group, laneEnds.Count);
                    group.Clear();
                    laneEnds.Clear();
                }

                double start = part.Start;
                int lane = laneEnds.FindIndex(end => end <= start + OverlapTolerance);

                if (lane < 0)
                {
                    lane = laneEnds.Count;
                    laneEnds.Add(part.End);
                }
                else
                {
                    laneEnds[lane] = part.End;
                }

                part.Lane = lane;
                group.Add(part);
                groupEnd = Math.Max(groupEnd, part.End);
            }

            SetLanes(group, laneEnds.Count);
        }

        private static void SetLanes(List<Part> group, int lanes)
        {
            foreach (Part member in group)
                member.Lanes = lanes;
        }

        /// <summary>
        /// Where a part's lane sits inside a cell that is <paramref name="cell"/> wide (or high): the cell is
        /// cut into equal lanes with a small gap between them, so the day itself never grows or shrinks.
        /// </summary>
        private static void LanePlacement(Part part, double cell, out double offset, out double size)
        {
            double step = (cell + LaneGap) / part.Lanes;
            offset = part.Lane * step;
            size = Math.Max(2, step - LaneGap);
        }

        private FrameworkElement Block(TimetableItem item, double width, double height)
        {
            Brush accent = TryFindResource("AccentBrush") as Brush ?? Brushes.Red;
            Brush ink = TryFindResource("LightAccentBrush") as Brush ?? Brushes.White;

            Grid block = new Grid { Width = width, Height = height, ClipToBounds = true, ToolTip = item.ToolTipText };

            Rectangle body = new Rectangle
            {
                Fill = item.Fill ?? Brushes.Transparent,
                Opacity = item.IsGhost ? 0.55 : 1.0,
                Stroke = item.Stroke ?? (item.IsGhost ? accent : null),
                StrokeThickness = item.IsGhost || item.Stroke != null ? 1 : 0
            };

            if (item.IsGhost)
                body.StrokeDashArray = new DoubleCollection { 3, 2 };

            block.Children.Add(body);

            if (!string.IsNullOrEmpty(item.Text) && width > 14 && height > 12)
            {
                block.Children.Add(new TextBlock
                {
                    Text = item.Text,
                    Foreground = ink,
                    FontFamily = new FontFamily("Montserrat"),
                    FontSize = 10,
                    Margin = new Thickness(5, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.NoWrap, // too long for the block: the block simply clips it
                    IsHitTestVisible = false
                });
            }

            return block;
        }
    }
}
