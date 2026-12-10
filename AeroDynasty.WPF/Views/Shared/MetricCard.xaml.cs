using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// A headline number with a label above it, an optional progress bar and a small caption under it:
    /// "LOAD FACTOR / 78% / [=====---] / seats filled this month". The consumer formats the value text,
    /// this control only lays it out, so it works for money, percentages and counts alike.
    /// </summary>
    public partial class MetricCard : UserControl
    {
        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(nameof(Label), typeof(string), typeof(MetricCard), new PropertyMetadata(null));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(string), typeof(MetricCard), new PropertyMetadata(null));

        public static readonly DependencyProperty CaptionProperty =
            DependencyProperty.Register(nameof(Caption), typeof(string), typeof(MetricCard), new PropertyMetadata(null));

        /// <summary>Colour of the big value. Null = the normal light text colour (use e.g. income/expense brushes to signal good/bad).</summary>
        public static readonly DependencyProperty ValueBrushProperty =
            DependencyProperty.Register(nameof(ValueBrush), typeof(Brush), typeof(MetricCard), new PropertyMetadata(null, OnValueBrushChanged));

        /// <summary>0 to 100. NaN (the default) hides the progress bar.</summary>
        public static readonly DependencyProperty ProgressProperty =
            DependencyProperty.Register(nameof(Progress), typeof(double), typeof(MetricCard), new PropertyMetadata(double.NaN, OnProgressChanged));

        public static readonly DependencyProperty ProgressBrushProperty =
            DependencyProperty.Register(nameof(ProgressBrush), typeof(Brush), typeof(MetricCard), new PropertyMetadata(null, OnProgressChanged));

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public string Caption
        {
            get => (string)GetValue(CaptionProperty);
            set => SetValue(CaptionProperty, value);
        }

        public Brush ValueBrush
        {
            get => (Brush)GetValue(ValueBrushProperty);
            set => SetValue(ValueBrushProperty, value);
        }

        public double Progress
        {
            get => (double)GetValue(ProgressProperty);
            set => SetValue(ProgressProperty, value);
        }

        public Brush ProgressBrush
        {
            get => (Brush)GetValue(ProgressBrushProperty);
            set => SetValue(ProgressBrushProperty, value);
        }

        public MetricCard()
        {
            InitializeComponent();
        }

        private static void OnValueBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is MetricCard card && card.ValueBrush != null)
                card.ValueText.Foreground = card.ValueBrush;
        }

        private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as MetricCard)?.UpdateProgress();
        }

        private void UpdateProgress()
        {
            if (ProgressGrid == null)
                return;

            if (double.IsNaN(Progress) || double.IsInfinity(Progress))
            {
                ProgressGrid.Visibility = Visibility.Collapsed;
                return;
            }

            double percent = Math.Max(0, Math.Min(100, Progress));

            ProgressGrid.Visibility = Visibility.Visible;
            FilledColumn.Width = new GridLength(percent, GridUnitType.Star);
            RestColumn.Width = new GridLength(100 - percent, GridUnitType.Star);

            if (ProgressBrush != null)
                FilledBar.Background = ProgressBrush;
        }
    }
}
