using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// Renders a 1.0-5.0 rating as 5 star glyphs (with genuine half-star fills, not just rounded whole
    /// stars) plus the exact value, e.g. "★★★★⯪ 4.3". Replaces the old RatingToStarsConverter, whose
    /// plain-string output could only round to a whole star count - Math.Round's default banker's
    /// rounding even collapsed 3.5 and 4.5 to the same "4 stars" with nothing to tell them apart.
    /// </summary>
    public partial class StarRating : UserControl
    {
        private const int StarCount = 5;
        private const double StarSize = 14;

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(double),
                typeof(StarRating),
                new PropertyMetadata(0.0, OnValueChanged));

        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public StarRating()
        {
            InitializeComponent();
            Rebuild();
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as StarRating)?.Rebuild();
        }

        /// <summary>
        /// Rounds to the nearest half star with AwayFromZero (not Math.Round's ToEven default, which
        /// is exactly what made 3.5 and 4.5 both render as "4 stars"), then draws each star as two
        /// overlapping glyphs: an outline star underneath, and a filled star on top clipped to just the
        /// filled fraction (0, half, or full width) - a half star this way actually shows half-filled
        /// instead of rounding away.
        /// </summary>
        private void Rebuild()
        {
            RootPanel.Children.Clear();

            Brush brush = TryFindResource("LightAccentBrush") as Brush ?? Brushes.White;
            double rounded = Math.Round(Value * 2, MidpointRounding.AwayFromZero) / 2.0;

            for (int i = 0; i < StarCount; i++)
            {
                double starValue = rounded - i;
                double fraction = starValue >= 1 ? 1.0 : starValue >= 0.5 ? 0.5 : 0.0;

                var cell = new Grid { Width = StarSize, Height = StarSize, Margin = new Thickness(0, 0, 1, 0) };

                cell.Children.Add(new TextBlock
                {
                    Text = "☆", // ☆
                    FontSize = StarSize,
                    Foreground = brush,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center
                });

                if (fraction > 0)
                {
                    cell.Children.Add(new Border
                    {
                        Width = StarSize * fraction,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        ClipToBounds = true,
                        Child = new TextBlock
                        {
                            Text = "★", // ★
                            FontSize = StarSize,
                            Foreground = brush,
                            HorizontalAlignment = HorizontalAlignment.Left,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    });
                }

                RootPanel.Children.Add(cell);
            }

            RootPanel.Children.Add(new TextBlock
            {
                Text = Value.ToString("0.0"),
                FontFamily = new FontFamily("Montserrat"),
                FontSize = 11,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = brush
            });
        }
    }
}
