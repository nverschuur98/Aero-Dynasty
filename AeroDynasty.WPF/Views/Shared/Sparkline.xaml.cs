using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// A tiny line chart of a list of numbers, with no axes or labels: just the shape of a trend, plus a
    /// dot on the latest value. Meant for table rows ("balance of the last 12 months"); anything that
    /// needs axes, several series or toggles is MultiTrendChart. Reassign <see cref="Values"/> to redraw.
    /// </summary>
    public partial class Sparkline : UserControl
    {
        private const double PlotPadding = 3;

        public static readonly DependencyProperty ValuesProperty =
            DependencyProperty.Register(nameof(Values), typeof(IEnumerable<double>), typeof(Sparkline),
                new PropertyMetadata(null, OnChanged));

        /// <summary>The line's colour. Null = the app's light text colour. Bind it to show good/bad (e.g. up or down trend).</summary>
        public static readonly DependencyProperty StrokeProperty =
            DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Sparkline),
                new PropertyMetadata(null, OnChanged));

        public IEnumerable<double> Values
        {
            get => (IEnumerable<double>)GetValue(ValuesProperty);
            set => SetValue(ValuesProperty, value);
        }

        public Brush Stroke
        {
            get => (Brush)GetValue(StrokeProperty);
            set => SetValue(StrokeProperty, value);
        }

        public Sparkline()
        {
            InitializeComponent();
        }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as Sparkline)?.Redraw();
        }

        private void Plot_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Redraw();
        }

        private void Redraw()
        {
            if (Plot == null)
                return;

            Plot.Children.Clear();

            List<double> values = (Values ?? Enumerable.Empty<double>())
                .Where(v => !double.IsNaN(v) && !double.IsInfinity(v))
                .ToList();

            double width = Plot.ActualWidth;
            double height = Plot.ActualHeight;

            if (values.Count < 2 || width <= 2 * PlotPadding || height <= 2 * PlotPadding)
                return;

            Brush stroke = Stroke ?? TryFindResource("LightAccentBrush") as Brush ?? Brushes.White;

            double min = values.Min();
            double max = values.Max();
            double span = max - min;

            PointCollection points = new PointCollection();

            for (int i = 0; i < values.Count; i++)
            {
                double x = PlotPadding + i * (width - 2 * PlotPadding) / (values.Count - 1);

                // A flat line sits in the middle rather than on the bottom edge.
                double fraction = span > 0 ? (values[i] - min) / span : 0.5;
                double y = height - PlotPadding - fraction * (height - 2 * PlotPadding);

                points.Add(new Point(x, y));
            }

            Plot.Children.Add(new Polyline { Points = points, Stroke = stroke, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round });

            Point last = points[points.Count - 1];
            Ellipse dot = new Ellipse { Width = 5, Height = 5, Fill = stroke };
            Canvas.SetLeft(dot, last.X - 2.5);
            Canvas.SetTop(dot, last.Y - 2.5);
            Plot.Children.Add(dot);
        }
    }
}
