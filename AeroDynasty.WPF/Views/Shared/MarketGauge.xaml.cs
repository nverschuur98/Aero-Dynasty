using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// Shows where a value sits against a reference on a green-to-coral scale: a thin tick for the
    /// market value, a white marker for the current value and a coral marker for a new one being
    /// considered. Used for ticket prices (cheaper than the market on the left, dearer on the right),
    /// but knows nothing about prices - it just places three numbers on one bar.
    /// </summary>
    public partial class MarketGauge : UserControl
    {
        private const double BarHeight = 8;

        public static readonly DependencyProperty MarketValueProperty = Register(nameof(MarketValue), double.NaN);
        public static readonly DependencyProperty CurrentValueProperty = Register(nameof(CurrentValue), double.NaN);
        public static readonly DependencyProperty NewValueProperty = Register(nameof(NewValue), double.NaN);

        /// <summary>Left end of the scale. NaN (the default) = 50% of the market value, widened to fit the other values.</summary>
        public static readonly DependencyProperty MinimumProperty = Register(nameof(Minimum), double.NaN);

        /// <summary>Right end of the scale. NaN (the default) = 150% of the market value, widened to fit the other values.</summary>
        public static readonly DependencyProperty MaximumProperty = Register(nameof(Maximum), double.NaN);

        public static readonly DependencyProperty LowTextProperty =
            DependencyProperty.Register(nameof(LowText), typeof(string), typeof(MarketGauge), new PropertyMetadata("cheaper"));

        public static readonly DependencyProperty HighTextProperty =
            DependencyProperty.Register(nameof(HighText), typeof(string), typeof(MarketGauge), new PropertyMetadata("dearer"));

        /// <summary>Centre caption, e.g. "market $92".</summary>
        public static readonly DependencyProperty MarketTextProperty =
            DependencyProperty.Register(nameof(MarketText), typeof(string), typeof(MarketGauge), new PropertyMetadata(null));

        private static DependencyProperty Register(string name, double defaultValue)
        {
            return DependencyProperty.Register(name, typeof(double), typeof(MarketGauge),
                new PropertyMetadata(defaultValue, (d, e) => (d as MarketGauge)?.Redraw()));
        }

        public double MarketValue { get => (double)GetValue(MarketValueProperty); set => SetValue(MarketValueProperty, value); }
        public double CurrentValue { get => (double)GetValue(CurrentValueProperty); set => SetValue(CurrentValueProperty, value); }
        public double NewValue { get => (double)GetValue(NewValueProperty); set => SetValue(NewValueProperty, value); }
        public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
        public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
        public string LowText { get => (string)GetValue(LowTextProperty); set => SetValue(LowTextProperty, value); }
        public string HighText { get => (string)GetValue(HighTextProperty); set => SetValue(HighTextProperty, value); }
        public string MarketText { get => (string)GetValue(MarketTextProperty); set => SetValue(MarketTextProperty, value); }

        public MarketGauge()
        {
            InitializeComponent();
        }

        private void GaugeCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Redraw();
        }

        private static bool IsSet(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        private void Redraw()
        {
            if (GaugeCanvas == null)
                return;

            GaugeCanvas.Children.Clear();

            double width = GaugeCanvas.ActualWidth;
            if (width <= 0 || !IsSet(MarketValue) || MarketValue <= 0)
                return;

            double min = IsSet(Minimum) ? Minimum : MarketValue * 0.5;
            double max = IsSet(Maximum) ? Maximum : MarketValue * 1.5;

            // Keep the markers on the scale: widen it (with a little breathing room) rather than clipping.
            foreach (double value in new[] { CurrentValue, NewValue })
            {
                if (!IsSet(value))
                    continue;

                min = Math.Min(min, value * 0.9);
                max = Math.Max(max, value * 1.1);
            }

            if (max <= min)
                return;

            Brush ink = TryFindResource("LightAccentBrush") as Brush ?? Brushes.White;
            Brush accent = TryFindResource("AccentBrush") as Brush ?? Brushes.Red;

            Color green = TryFindResource("IncomeColor") is Color c1 ? c1 : Colors.Green;
            Color gold = TryFindResource("WarningColor") is Color c2 ? c2 : Colors.Gold;
            Color coral = TryFindResource("AccentColor") is Color c3 ? c3 : Colors.Red;

            LinearGradientBrush scale = new LinearGradientBrush();
            scale.StartPoint = new Point(0, 0.5);
            scale.EndPoint = new Point(1, 0.5);
            scale.GradientStops.Add(new GradientStop(green, 0));
            scale.GradientStops.Add(new GradientStop(gold, 0.6));
            scale.GradientStops.Add(new GradientStop(coral, 1));

            Rectangle bar = new Rectangle { Width = width, Height = BarHeight, Fill = scale, Opacity = 0.55 };
            Canvas.SetTop(bar, (GaugeCanvas.ActualHeight - BarHeight) / 2);
            GaugeCanvas.Children.Add(bar);

            AddMarker(Position(MarketValue, min, max, width), ink, 1, 14, 0.5);

            if (IsSet(CurrentValue))
                AddMarker(Position(CurrentValue, min, max, width), ink, 2, 18, 1.0);

            if (IsSet(NewValue))
                AddMarker(Position(NewValue, min, max, width), accent, 3, 20, 1.0);
        }

        private static double Position(double value, double min, double max, double width)
        {
            return Math.Max(0, Math.Min(1, (value - min) / (max - min))) * width;
        }

        private void AddMarker(double x, Brush brush, double thickness, double height, double opacity)
        {
            Rectangle marker = new Rectangle { Width = thickness, Height = height, Fill = brush, Opacity = opacity };
            Canvas.SetLeft(marker, Math.Max(0, x - thickness / 2));
            Canvas.SetTop(marker, (GaugeCanvas.ActualHeight - height) / 2);
            GaugeCanvas.Children.Add(marker);
        }
    }
}
