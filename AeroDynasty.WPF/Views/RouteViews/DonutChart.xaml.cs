using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AeroDynasty.WPF.Views.Behaviors;

namespace AeroDynasty.WPF.Views.RouteViews
{
    /// <summary>
    /// Fixed-size (200x200) donut chart - proportions only, no built-in legend (the consuming view's
    /// checkbox-list legend next to the companion trend chart already names/colors the same
    /// categories). Each wedge gets a hover tooltip with its label and value.
    /// </summary>
    public partial class DonutChart : UserControl
    {
        private const double OuterRadius = 88;
        private const double InnerRadius = 50;
        private static readonly Point Center = new Point(100, 100);

        public static readonly DependencyProperty SlicesProperty =
            DependencyProperty.Register(
                nameof(Slices),
                typeof(IEnumerable<DonutSlice>),
                typeof(DonutChart),
                new PropertyMetadata(null, OnSlicesChanged));

        public IEnumerable<DonutSlice> Slices
        {
            get => (IEnumerable<DonutSlice>)GetValue(SlicesProperty);
            set => SetValue(SlicesProperty, value);
        }

        public DonutChart()
        {
            InitializeComponent();
        }

        private static void OnSlicesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DonutChart chart)
                chart.Draw();
        }

        private void Draw()
        {
            ChartCanvas.Children.Clear();

            List<DonutSlice> slices = Slices?.Where(s => s.Value > 0).ToList();
            double total = slices?.Sum(s => s.Value) ?? 0;

            if (slices == null || slices.Count == 0 || total <= 0)
            {
                DrawEmptyState();
                return;
            }

            double startAngle = -90; // 12 o'clock

            foreach (DonutSlice slice in slices)
            {
                double sweep = 360.0 * (slice.Value / total);
                double endAngle = startAngle + sweep;

                Path wedge = new Path
                {
                    Fill = slice.Color,
                    Data = BuildWedgeGeometry(startAngle, endAngle),
                    ToolTip = AppTooltip.Build(slice.Label, slice.Value.ToString("C0"))
                };

                ChartCanvas.Children.Add(wedge);

                startAngle = endAngle;
            }
        }

        /// <summary>
        /// A plain grey ring instead of a blank canvas when there's nothing to show yet (e.g. a route
        /// with no flights in the trailing 12 months) - still reads as "a donut chart with no data"
        /// rather than looking like the control failed to render at all.
        /// </summary>
        private void DrawEmptyState()
        {
            var emptyBrush = new SolidColorBrush((Color)FindResource("LightAccentColorD40")) { Opacity = 0.35 };

            ChartCanvas.Children.Add(new Path
            {
                Fill = emptyBrush,
                Data = BuildWedgeGeometry(-90, 269.99),
                ToolTip = AppTooltip.Build("No data yet", "This route has no recorded activity in the last 12 months")
            });
        }

        /// <summary>
        /// One donut wedge: outer arc, a line in to the inner radius, the inner arc back, closed.
        /// A full-circle single-slice case (sweep >= ~360, i.e. only one non-zero slice) is nudged
        /// just under 360 degrees, since a single ArcSegment can't represent a full circle (start and
        /// end points would coincide, degenerating to nothing).
        /// </summary>
        private static Geometry BuildWedgeGeometry(double startAngleDegrees, double endAngleDegrees)
        {
            if (endAngleDegrees - startAngleDegrees >= 359.99)
                endAngleDegrees = startAngleDegrees + 359.99;

            bool isLargeArc = (endAngleDegrees - startAngleDegrees) > 180;

            Point outerStart = PointOnCircle(OuterRadius, startAngleDegrees);
            Point outerEnd = PointOnCircle(OuterRadius, endAngleDegrees);
            Point innerEnd = PointOnCircle(InnerRadius, endAngleDegrees);
            Point innerStart = PointOnCircle(InnerRadius, startAngleDegrees);

            PathFigure figure = new PathFigure { StartPoint = outerStart, IsClosed = true };

            figure.Segments.Add(new ArcSegment(outerEnd, new Size(OuterRadius, OuterRadius), 0, isLargeArc, SweepDirection.Clockwise, true));
            figure.Segments.Add(new LineSegment(innerEnd, true));
            figure.Segments.Add(new ArcSegment(innerStart, new Size(InnerRadius, InnerRadius), 0, isLargeArc, SweepDirection.Counterclockwise, true));

            PathGeometry geometry = new PathGeometry();
            geometry.Figures.Add(figure);

            return geometry;
        }

        private static Point PointOnCircle(double radius, double angleDegrees)
        {
            double angleRadians = angleDegrees * Math.PI / 180.0;
            return new Point(Center.X + radius * Math.Cos(angleRadians), Center.Y + radius * Math.Sin(angleRadians));
        }
    }
}
