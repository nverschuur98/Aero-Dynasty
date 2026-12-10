using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// A horizontal bar split into proportional, coloured segments, each with optional text inside and
    /// a caption underneath. One control for every "share of a whole" strip: a round trip's
    /// out/turnaround/back/turnaround split, a market share per cabin, a seat split.
    /// Consumers bind <see cref="Segments"/> to a list of <see cref="BarSegment"/> and reassign it to
    /// redraw (same convention as MultiTrendChart's Series).
    /// </summary>
    public partial class SegmentedBar : UserControl
    {
        public static readonly DependencyProperty SegmentsProperty =
            DependencyProperty.Register(
                nameof(Segments),
                typeof(IEnumerable<BarSegment>),
                typeof(SegmentedBar),
                new PropertyMetadata(null, OnLayoutPropertyChanged));

        public static readonly DependencyProperty BarHeightProperty =
            DependencyProperty.Register(
                nameof(BarHeight),
                typeof(double),
                typeof(SegmentedBar),
                new PropertyMetadata(24.0, OnLayoutPropertyChanged));

        /// <summary>Whether the caption row under the bar is shown (when at least one segment has a Label).</summary>
        public static readonly DependencyProperty ShowLabelsProperty =
            DependencyProperty.Register(
                nameof(ShowLabels),
                typeof(bool),
                typeof(SegmentedBar),
                new PropertyMetadata(true, OnLayoutPropertyChanged));

        public IEnumerable<BarSegment> Segments
        {
            get => (IEnumerable<BarSegment>)GetValue(SegmentsProperty);
            set => SetValue(SegmentsProperty, value);
        }

        public double BarHeight
        {
            get => (double)GetValue(BarHeightProperty);
            set => SetValue(BarHeightProperty, value);
        }

        public bool ShowLabels
        {
            get => (bool)GetValue(ShowLabelsProperty);
            set => SetValue(ShowLabelsProperty, value);
        }

        public SegmentedBar()
        {
            InitializeComponent();
            Rebuild();
        }

        private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as SegmentedBar)?.Rebuild();
        }

        private void Rebuild()
        {
            BarGrid.Children.Clear();
            BarGrid.ColumnDefinitions.Clear();
            LabelGrid.Children.Clear();
            LabelGrid.ColumnDefinitions.Clear();

            BarGrid.Height = BarHeight;

            Brush ink = TryFindResource("AccentInkBrush") as Brush ?? Brushes.Black;
            Brush faint = TryFindResource("LightAccentBrush") as Brush ?? Brushes.White;
            Brush empty = TryFindResource("LightTransparentBackgroundBrush") as Brush ?? Brushes.Transparent;

            List<BarSegment> segments = (Segments ?? Enumerable.Empty<BarSegment>()).Where(s => s != null && s.Value > 0).ToList();

            // Nothing to show: a single empty track, so the control keeps its place in the layout.
            if (segments.Count == 0)
            {
                BarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                BarGrid.Children.Add(new Border { Background = empty });
                LabelGrid.Visibility = Visibility.Collapsed;
                return;
            }

            bool anyLabel = ShowLabels && segments.Any(s => !string.IsNullOrEmpty(s.Label));
            LabelGrid.Visibility = anyLabel ? Visibility.Visible : Visibility.Collapsed;

            for (int i = 0; i < segments.Count; i++)
            {
                BarSegment segment = segments[i];
                GridLength width = new GridLength(segment.Value, GridUnitType.Star);

                BarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
                LabelGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });

                Border block = new Border
                {
                    Background = segment.Fill ?? empty,
                    ToolTip = segment.ToolTipText,
                    ClipToBounds = true
                };

                if (!string.IsNullOrEmpty(segment.Text))
                {
                    block.Child = new TextBlock
                    {
                        Text = segment.Text,
                        Foreground = segment.TextBrush ?? ink,
                        FontFamily = new FontFamily("Montserrat"),
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };
                }

                Grid.SetColumn(block, i);
                BarGrid.Children.Add(block);

                if (anyLabel)
                {
                    TextBlock caption = new TextBlock
                    {
                        Text = segment.Label,
                        Foreground = faint,
                        Opacity = 0.6,
                        FontFamily = new FontFamily("Montserrat"),
                        FontSize = 10,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };

                    Grid.SetColumn(caption, i);
                    LabelGrid.Children.Add(caption);
                }
            }
        }
    }
}
