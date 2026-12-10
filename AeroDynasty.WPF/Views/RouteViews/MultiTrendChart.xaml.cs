using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AeroDynasty.WPF.Views.RouteViews
{
    /// <summary>
    /// Multiple toggleable trend lines sharing one dynamically-scaled axis (see ChartAxisScaling) -
    /// the checkbox legend that toggles TrendSeries.IsVisible lives in the consuming view, not here;
    /// this control just redraws whenever a bound series' visibility changes. Supersedes the older,
    /// single-series TrendSparkline (which this replaces everywhere it was used).
    /// </summary>
    public partial class MultiTrendChart : UserControl
    {
        private const double LabelReservedWidth = 58;
        private const double LabelReservedBottom = 24;
        private const double TitleReservedHeight = 22;
        private const double MinPixelsPerMonthLabel = 55;
        private const double MinPixelsPerYLabel = 42;

        private static readonly Color FaintLineColor = Color.FromArgb(255, 224, 225, 221); // LightAccentColor, faded via Opacity below
        private const double FaintLineOpacity = 0.12;
        private const double AxisLineOpacity = 0.55;

        public static readonly DependencyProperty SeriesProperty =
            DependencyProperty.Register(
                nameof(Series),
                typeof(IEnumerable<TrendSeries>),
                typeof(MultiTrendChart),
                new PropertyMetadata(null, OnSeriesChanged));

        public IEnumerable<TrendSeries> Series
        {
            get => (IEnumerable<TrendSeries>)GetValue(SeriesProperty);
            set => SetValue(SeriesProperty, value);
        }

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(
                nameof(Title),
                typeof(string),
                typeof(MultiTrendChart),
                new PropertyMetadata(null, OnSeriesChanged));

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        private List<TrendSeries> _subscribed = new List<TrendSeries>();

        public MultiTrendChart()
        {
            InitializeComponent();
        }

        private static void OnSeriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is MultiTrendChart chart)
                chart.Resubscribe();
        }

        private void Resubscribe()
        {
            foreach (TrendSeries series in _subscribed)
                series.PropertyChanged -= Series_PropertyChanged;

            _subscribed = Series?.ToList() ?? new List<TrendSeries>();

            foreach (TrendSeries series in _subscribed)
                series.PropertyChanged += Series_PropertyChanged;

            Draw();
        }

        private void Series_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TrendSeries.IsVisible))
                Draw();
        }

        private void ChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Draw();
        }

        private void Draw()
        {
            ChartCanvas.Children.Clear();

            List<TrendSeries> visible = _subscribed.Where(s => s.IsVisible).ToList();
            double totalWidth = ChartCanvas.ActualWidth;
            double totalHeight = ChartCanvas.ActualHeight;

            if (totalWidth <= 0 || totalHeight <= 0)
                return;

            double titleHeight = string.IsNullOrEmpty(Title) ? 0 : TitleReservedHeight;

            if (titleHeight > 0)
            {
                ChartCanvas.Children.Add(new TextBlock
                {
                    Text = Title,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Montserrat"),
                    Foreground = (Brush)FindResource("LightAccentBrush")
                });
            }

            if (visible.Count == 0)
                return;

            // Every series is expected to share the same date range (all derived from the same
            // route's rolling Months window) - the first visible series' dates drive the X axis.
            List<(DateTime Date, double Value)> referencePoints = visible[0].Values.ToList();
            int pointCount = referencePoints.Count;

            if (pointCount < 2)
                return;

            bool anyPercentage = visible.Any(s => s.IsPercentage);
            IEnumerable<double> allValues = visible.SelectMany(s => s.Values.Select(v => v.Value));
            (double min, double max) = ChartAxisScaling.GetBounds(allValues, anyPercentage);
            double range = max - min;

            double plotLeft = LabelReservedWidth;
            double plotTop = titleHeight;
            double plotWidth = Math.Max(0, totalWidth - plotLeft);
            double plotBottom = Math.Max(plotTop, totalHeight - LabelReservedBottom);
            double plotHeight = Math.Max(0, plotBottom - plotTop);

            DrawYAxis(min, max, range, anyPercentage, plotLeft, plotTop, plotBottom, plotHeight, totalWidth);
            AddLine(plotLeft, plotTop, plotLeft, plotBottom, strong: true); // Left axis border

            foreach (TrendSeries series in visible)
            {
                List<(DateTime Date, double Value)> points = series.Values.ToList();

                Polyline line = new Polyline
                {
                    Stroke = series.Color,
                    StrokeThickness = 2,
                    StrokeLineJoin = PenLineJoin.Round
                };

                for (int i = 0; i < points.Count; i++)
                {
                    double x = plotLeft + plotWidth * i / Math.Max(1, points.Count - 1);
                    double normalized = range > 0 ? (points[i].Value - min) / range : 0.5;
                    double y = plotBottom - (normalized * plotHeight);

                    line.Points.Add(new Point(x, y));
                }

                ChartCanvas.Children.Add(line);
            }

            // X-axis: label as many evenly-spaced months as fit without crowding, always including
            // the last (current) month.
            int maxLabels = Math.Max(2, (int)(plotWidth / MinPixelsPerMonthLabel) + 1);
            int step = Math.Max(1, (int)Math.Ceiling((double)(pointCount - 1) / (maxLabels - 1)));

            for (int i = 0; i < pointCount; i += step)
            {
                double x = plotLeft + plotWidth * i / Math.Max(1, pointCount - 1);
                AddLabel(FormatMonthLabel(referencePoints[i].Date), left: x - 18, top: totalHeight - LabelReservedBottom + 6, centered: true, width: 36);
            }

            int lastIndex = pointCount - 1;
            if ((lastIndex % step) != 0)
            {
                double x = plotLeft + plotWidth * lastIndex / Math.Max(1, pointCount - 1);
                AddLabel(FormatMonthLabel(referencePoints[lastIndex].Date), left: x - 18, top: totalHeight - LabelReservedBottom + 6, centered: true, width: 36);
            }
        }

        /// <summary>
        /// Draws the y-axis: value ticks spaced at a "nice" round step (1/2/5 x a power of 10, picked
        /// to land close to MinPixelsPerYLabel apart) rather than naively dividing the range into N
        /// even fractional slices - which was the previous approach, and produced garbage like
        /// "1, 0, 0, -1" for a small range, since evenly-dividing (say) [-1, 1] into quarters gives
        /// -1, -0.333, 0.333, 1, none of which is really zero but all of which round to "0" at zero
        /// decimals, and a separately-inserted exact 0 on top of that made it worse. A nice step
        /// guarantees 0 is a real tick whenever the range crosses zero (0 is a multiple of any step),
        /// and the label decimal count is derived from the step size so adjacent ticks never collide
        /// when formatted. Every tick gets a faint gridline, except the zero tick (if any), which uses
        /// the same strong style as the axis border - and the bottom border, always drawn strong
        /// regardless of whether it happens to be the zero line.
        /// </summary>
        private void DrawYAxis(double min, double max, double range, bool isPercentage, double plotLeft, double plotTop, double plotBottom, double plotHeight, double totalWidth)
        {
            int targetTicks = Math.Max(2, (int)(plotHeight / MinPixelsPerYLabel) + 1);
            double step = ComputeNiceStep(range, targetTicks);
            int decimals = step > 0 ? Math.Max(0, (int)Math.Ceiling(-Math.Log10(step))) : 0;
            string valueFormat = isPercentage ? $"{{0:N{decimals}}}%" : $"{{0:N{decimals}}}";

            double firstTick = Math.Ceiling(min / step) * step;

            for (double value = firstTick; value <= max + step * 0.001; value += step)
            {
                // Rounds off float drift from repeated += step additions, and replaces IEEE negative
                // zero with positive zero (-0.0 == 0.0 is true, but "N0"-formatting -0.0 can print as
                // "-0") so the axis never shows a minus sign in front of its own zero line.
                double roundedValue = Math.Round(value, decimals + 4);
                if (roundedValue == 0)
                    roundedValue = 0.0;

                double normalized = range > 0 ? (roundedValue - min) / range : 0.5;
                double y = plotBottom - (normalized * plotHeight);
                bool isZero = Math.Abs(roundedValue) < step * 0.0001;

                // The bottom border is drawn separately (always strong, regardless of value), so skip
                // a redundant duplicate line there - but still fall through to draw its label.
                if (!IsNear(y, plotBottom))
                    AddLine(plotLeft, y, totalWidth, y, strong: isZero);

                AddLabel(string.Format(valueFormat, roundedValue), left: 0, top: y - 6, rightAlignWidth: plotLeft - 6);
            }

            AddLine(plotLeft, plotBottom, totalWidth, plotBottom, strong: true); // Bottom axis border
        }

        /// <summary>
        /// Picks a "nice" step (1, 2, or 5 x a power of 10) closest to range/targetTicks without going
        /// under it - the standard approach for chart axis ticks, since it's what keeps 0 always
        /// exactly reachable and gives round, non-colliding labels.
        /// </summary>
        private static double ComputeNiceStep(double range, int targetTicks)
        {
            if (range <= 0)
                return 1;

            double rawStep = range / targetTicks;
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));
            double normalized = rawStep / magnitude;

            double niceNormalized;
            if (normalized <= 1) niceNormalized = 1;
            else if (normalized <= 2) niceNormalized = 2;
            else if (normalized <= 5) niceNormalized = 5;
            else niceNormalized = 10;

            return niceNormalized * magnitude;
        }

        private static bool IsNear(double a, double b) => Math.Abs(a - b) < 0.5;

        private void AddLine(double x1, double y1, double x2, double y2, bool strong)
        {
            ChartCanvas.Children.Add(new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = new SolidColorBrush(FaintLineColor),
                StrokeThickness = strong ? 1.4 : 1,
                Opacity = strong ? AxisLineOpacity : FaintLineOpacity
            });
        }

        /// <summary>
        /// "Jan'46" - built with string.Format rather than DateTime's own custom format strings,
        /// since a bare apostrophe there starts a literal-quote section (needs escaping as \') and
        /// throws a FormatException at render time otherwise.
        /// </summary>
        private static string FormatMonthLabel(DateTime date)
        {
            return $"{date:MMM}'{date:yy}";
        }

        private void AddLabel(string text, double top, double? left = null, double? right = null, bool centered = false, double width = 0, double? rightAlignWidth = null)
        {
            TextBlock label = new TextBlock
            {
                Text = text,
                FontSize = 9,
                FontFamily = new FontFamily("Montserrat"),
                Foreground = (Brush)FindResource("LightAccentBrush"),
                Opacity = 0.6
            };

            if (centered)
            {
                label.Width = width;
                label.TextAlignment = TextAlignment.Center;
            }
            else if (rightAlignWidth.HasValue)
            {
                label.Width = Math.Max(0, rightAlignWidth.Value);
                label.TextAlignment = TextAlignment.Right;
            }

            if (left.HasValue)
                Canvas.SetLeft(label, left.Value);
            if (right.HasValue)
                Canvas.SetRight(label, right.Value);

            Canvas.SetTop(label, top);
            ChartCanvas.Children.Add(label);
        }
    }
}
