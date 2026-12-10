using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// A top view of an airliner with its seats, nose to the left. <see cref="Sections"/> are drawn front to
    /// back in the order given; cabin length that is not used stays empty at the back. The wings are cut off
    /// on purpose - at full span they would dwarf the cabin. <see cref="IsCompact"/> is the mini map.
    /// It is drawn on a fixed canvas that is scaled to the width it is given. Reassign Sections to redraw.
    /// </summary>
    public class CabinMap : UserControl
    {
        private const double CanvasWidth = 1000;
        private const double FuselageHeight = 112;
        private const double FuselageEnd = 940;
        private const double CabinStart = 96;
        private const double CabinEnd = 920;
        private const double AisleWidth = 14;
        private const double SeatGap = 3;

        public static readonly DependencyProperty SectionsProperty =
            DependencyProperty.Register(nameof(Sections), typeof(IEnumerable<CabinMapSection>), typeof(CabinMap),
                new PropertyMetadata(null, OnLayoutPropertyChanged));

        public static readonly DependencyProperty CabinLengthProperty =
            DependencyProperty.Register(nameof(CabinLength), typeof(double), typeof(CabinMap),
                new PropertyMetadata(0.0, OnLayoutPropertyChanged));

        public static readonly DependencyProperty IsCompactProperty =
            DependencyProperty.Register(nameof(IsCompact), typeof(bool), typeof(CabinMap),
                new PropertyMetadata(false, OnLayoutPropertyChanged));

        public static readonly DependencyProperty ShowFreeSpaceProperty =
            DependencyProperty.Register(nameof(ShowFreeSpace), typeof(bool), typeof(CabinMap),
                new PropertyMetadata(false, OnLayoutPropertyChanged));

        /// <summary>Outlines the cabin length that no seat uses.</summary>
        public bool ShowFreeSpace
        {
            get => (bool)GetValue(ShowFreeSpaceProperty);
            set => SetValue(ShowFreeSpaceProperty, value);
        }

        public IEnumerable<CabinMapSection> Sections
        {
            get => (IEnumerable<CabinMapSection>)GetValue(SectionsProperty);
            set => SetValue(SectionsProperty, value);
        }

        /// <summary>The whole cabin the airframe has room for.</summary>
        public double CabinLength
        {
            get => (double)GetValue(CabinLengthProperty);
            set => SetValue(CabinLengthProperty, value);
        }

        public bool IsCompact
        {
            get => (bool)GetValue(IsCompactProperty);
            set => SetValue(IsCompactProperty, value);
        }

        private readonly Canvas _canvas = new Canvas { Width = CanvasWidth };

        public CabinMap()
        {
            Content = new Viewbox { Child = _canvas, Stretch = Stretch.Uniform };
            Loaded += (s, e) => Draw();
        }

        private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as CabinMap)?.Draw();
        }

        private void Draw()
        {
            _canvas.Children.Clear();

            double wing = IsCompact ? 34 : 110;
            _canvas.Height = FuselageHeight + 2 * wing;

            double top = wing;
            double bottom = wing + FuselageHeight;
            double middle = wing + FuselageHeight / 2;

            Brush skin = Resource("PrimaryBrush", Brushes.DimGray);
            Brush outline = Resource("ControlBorderBrush", Brushes.Gray);
            Brush text = Resource("LightAccentBrush", Brushes.White);

            // Wings swept back, and the tailplane
            AddShape(skin, new Point(390, top), new Point(560, top), new Point(640, 0), new Point(570, 0));
            AddShape(skin, new Point(390, bottom), new Point(560, bottom), new Point(640, _canvas.Height), new Point(570, _canvas.Height));
            double tail = Math.Min(wing, 55);
            AddShape(skin, new Point(870, top), new Point(930, top), new Point(985, top - tail), new Point(952, top - tail));
            AddShape(skin, new Point(870, bottom), new Point(930, bottom), new Point(985, bottom + tail), new Point(952, bottom + tail));

            // Tail cone, then the fuselage with its rounded nose
            AddShape(skin, new Point(FuselageEnd - 20, top), new Point(CanvasWidth, middle - 6),
                new Point(CanvasWidth, middle + 6), new Point(FuselageEnd - 20, bottom));

            Border fuselage = new Border
            {
                Width = FuselageEnd,
                Height = FuselageHeight,
                Background = Resource("BackgroundGradient", skin),
                BorderBrush = outline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(FuselageHeight / 2, 18, 18, FuselageHeight / 2)
            };
            Place(fuselage, 0, top);

            if (!IsCompact)
            {
                TextBlock cockpit = new TextBlock
                {
                    Text = "Cockpit",
                    Foreground = text,
                    Opacity = 0.6,
                    FontFamily = new FontFamily("Montserrat"),
                    FontSize = 13
                };
                Place(cockpit, 26, middle - 9);
            }

            DrawSeats(middle);
        }

        private void DrawSeats(double middle)
        {
            if (Sections == null)
                return;

            double used = 0;
            foreach (CabinMapSection section in Sections)
                used += Rows(section) * section.RowLength;

            // A cabin that is too full still has to fit in the drawing, so it is scaled down as a whole.
            double length = Math.Max(CabinLength, used);
            if (length <= 0)
                return;

            double scale = (CabinEnd - CabinStart) / length;
            double x = CabinStart;

            foreach (CabinMapSection section in Sections)
            {
                int abreast = Math.Max(1, section.Abreast);
                double rowWidth = section.RowLength * scale;
                double seatHeight = Math.Min(30, (FuselageHeight - 16 - AisleWidth - (abreast - 1) * SeatGap) / abreast);
                double blockHeight = abreast * seatHeight + (abreast - 1) * SeatGap + (abreast > 1 ? AisleWidth : 0);
                int left = section.Seats;

                for (int row = 0; row < Rows(section); row++, x += rowWidth)
                {
                    double y = middle - blockHeight / 2;

                    for (int seat = 0; seat < abreast && left > 0; seat++, left--)
                    {
                        // The aisle splits the row, with the odd seat on the first side
                        if (abreast > 1 && seat == (abreast + 1) / 2)
                            y += AisleWidth;

                        Place(new Rectangle
                        {
                            Width = rowWidth * 0.68,
                            Height = seatHeight,
                            RadiusX = 2,
                            RadiusY = 2,
                            Fill = section.Fill,
                            ToolTip = section.Label
                        }, x, y);

                        y += seatHeight + SeatGap;
                    }
                }
            }

            // A sliver too narrow to read as room is left out
            if (ShowFreeSpace && CabinEnd - x > 8)
            {
                Place(new Rectangle
                {
                    Width = CabinEnd - x,
                    Height = FuselageHeight - 28,
                    Stroke = Resource("LightAccentBrush", Brushes.White),
                    StrokeDashArray = new DoubleCollection { 4, 4 },
                    Opacity = 0.35,
                    ToolTip = "Free"
                }, x, middle - (FuselageHeight - 28) / 2);
            }
        }

        private static int Rows(CabinMapSection section)
        {
            return (int)Math.Ceiling(section.Seats / (double)Math.Max(1, section.Abreast));
        }

        private Brush Resource(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

        private void AddShape(Brush fill, params Point[] points)
        {
            _canvas.Children.Add(new Polygon { Points = new PointCollection(points), Fill = fill });
        }

        private void Place(UIElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            _canvas.Children.Add(element);
        }
    }
}
