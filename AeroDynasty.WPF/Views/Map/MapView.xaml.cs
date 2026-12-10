using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.WPF.Views.Behaviors;

namespace AeroDynasty.WPF.Views.Map
{
    /// <summary>
    /// Interaction logic for MapView.xaml
    /// </summary>
    public partial class MapView : UserControl, INotifyPropertyChanged
    {
        // Private vars
        private bool isPanning = false;
        private Point panStart;
        private const double MapHeight = 398.9;
        private const double MapWidth = 798;
        private const double ZoomFactor = 1.1;
        private const double AbsoluteMinZoom = 1;
        private const double MaxZoom = 40.0;
        private const int GreatCircleSegments = 32;
        private const double MarkerScreenSize = 7; // Fallback on-screen marker diameter (no airport size tier available), regardless of zoom
        private const double MarkerStrokeThickness = 1; // Constant on-screen marker border thickness
        private const double RouteLineScreenSize = 2.5; // Constant on-screen route line width, same treatment as marker sizing
        private const double RouteHitAreaScreenSize = 6; // Constant on-screen hit-area width - kept wider than RouteLineScreenSize at every zoom so hovering the visible line reliably lands on it

        // Primary dot diameter per airport size tier - a deliberately tight range (5px to 8px) so the
        // dot itself stays close to uniform; VeryLarge/Largest don't grow the dot further, they get an
        // added ring instead (see _markerRingOffsetByTier).
        private static readonly Dictionary<Core.Enums.AirportSize, double> _markerSizeByTier = new Dictionary<Core.Enums.AirportSize, double>
        {
            { Core.Enums.AirportSize.Smallest, 5 },
            { Core.Enums.AirportSize.VerySmall, 5.75 },
            { Core.Enums.AirportSize.Small, 6.5 },
            { Core.Enums.AirportSize.Medium, 7.25 },
            { Core.Enums.AirportSize.Large, 8 },
            { Core.Enums.AirportSize.VeryLarge, 8 },
            { Core.Enums.AirportSize.Largest, 8 },
        };

        // How much bigger (in on-screen px) a secondary ring around the dot should be than the dot
        // itself, for tiers that get one. Tiers absent here get no ring at all.
        private static readonly Dictionary<Core.Enums.AirportSize, double> _markerRingOffsetByTier = new Dictionary<Core.Enums.AirportSize, double>
        {
            { Core.Enums.AirportSize.VeryLarge, 4 },
            { Core.Enums.AirportSize.Largest, 5 },
        };

        // Resolved once per LoadData() pass instead of via FindResource per marker/line - for a map
        // with thousands of airports, that was thousands of resource-dictionary lookups on every load.
        private Brush _accentBrush;
        private Brush _secondaryBrush;
        private Brush _redTransparentBrush;
        private Brush _blueTransparentBrush;

        // Color per airport size tier - a tight 3-band gradient (only the "10" shades either side of
        // the plain AccentColor) rather than spanning the whole tint/shade family, so most tiers (the
        // 3 in the middle) look exactly like the original uniform accent-colored dots, with only the
        // extremes nudged. Built once in CacheBrushes(), not per marker.
        private Dictionary<Core.Enums.AirportSize, Brush> _markerBrushByTier;

        // Public vars
        public static readonly DependencyProperty IsControllableProperty =
            DependencyProperty.Register(
                "IsControllable",
                typeof(bool),
                typeof(MapView),
                new PropertyMetadata(false));

        public static readonly DependencyProperty SetSecondaryAirportsProperty =
            DependencyProperty.Register(
                "SetSecondaryAirports",
                typeof(bool),
                typeof(MapView),
                new PropertyMetadata(false));

        public static readonly DependencyProperty AirportProperty =
            DependencyProperty.Register(
                "Airport",
                typeof(Core.Models.AirportModels.Airport),
                typeof(MapView),
                new PropertyMetadata(null, OnDataChanged));

        public static readonly DependencyProperty AirportsProperty =
            DependencyProperty.Register(
                "Airports",
                typeof(ICollectionView),
                typeof(MapView),
                new PropertyMetadata(null, OnDataChanged));

        public static readonly DependencyProperty RoutesProperty =
            DependencyProperty.Register(
                "Routes",
                typeof(ICollectionView),
                typeof(MapView),
                new PropertyMetadata(null, OnDataChanged));

        /// <summary>
        /// A route that does not exist yet, drawn as a dashed accent line between its two airports (and the
        /// map frames both of them) - so a screen that is about to create a route can show which one.
        /// Draws only the line and the two markers; it is not clickable and is not part of Routes.
        /// </summary>
        public static readonly DependencyProperty PreviewRouteProperty =
            DependencyProperty.Register(
                "PreviewRoute",
                typeof(Core.Models.RouteModels.Route),
                typeof(MapView),
                new PropertyMetadata(null, OnDataChanged));

        public Core.Models.RouteModels.Route PreviewRoute
        {
            get { return (Core.Models.RouteModels.Route)GetValue(PreviewRouteProperty); }
            set { SetValue(PreviewRouteProperty, value); }
        }

        public bool IsControllable
        {
            get { return (bool)GetValue(IsControllableProperty); }
            set { SetValue(IsControllableProperty, value); }
        }

        public bool SetSecondaryAirports
        {
            get { return (bool)GetValue(SetSecondaryAirportsProperty); }
            set { SetValue(SetSecondaryAirportsProperty, value); }
        }

        public Core.Models.AirportModels.Airport Airport
        {
            get { return (Core.Models.AirportModels.Airport)GetValue(AirportProperty); }
            set { SetValue(AirportProperty, value); }
        }

        public ICollectionView Airports
        {
            get { return (ICollectionView)GetValue(AirportsProperty); }
            set { SetValue(AirportsProperty, value); }
        }

        public ICollectionView Routes
        {
            get { return (ICollectionView)GetValue(RoutesProperty); }
            set { SetValue(RoutesProperty, value); }
        }

        public static readonly DependencyProperty AirportClickCommandProperty =
            DependencyProperty.Register(
                "AirportClickCommand",
                typeof(ICommand),
                typeof(MapView),
                new PropertyMetadata(null));

        public static readonly DependencyProperty RouteClickCommandProperty =
            DependencyProperty.Register(
                "RouteClickCommand",
                typeof(ICommand),
                typeof(MapView),
                new PropertyMetadata(null));

        /// <summary>
        /// Invoked with the clicked Airport when an airport marker is clicked, if bound. Hover
        /// tooltips on markers work regardless of whether this is bound.
        /// </summary>
        public ICommand AirportClickCommand
        {
            get { return (ICommand)GetValue(AirportClickCommandProperty); }
            set { SetValue(AirportClickCommandProperty, value); }
        }

        /// <summary>
        /// Invoked with the clicked Route when a route line is clicked, if bound. Hover tooltips on
        /// route lines work regardless of whether this is bound.
        /// </summary>
        public ICommand RouteClickCommand
        {
            get { return (ICommand)GetValue(RouteClickCommandProperty); }
            set { SetValue(RouteClickCommandProperty, value); }
        }

        // Constructor
        public MapView()
        {
            InitializeComponent();
            MapCanvas.MouseWheel += MapCanvas_MouseWheel;
            MapCanvas.MouseDown += MapCanvas_MouseDown;
            MapCanvas.MouseMove += MapCanvas_MouseMove;
            MapCanvas.MouseUp += MapCanvas_MouseUp;
            SizeChanged += MapView_SizeChanged;

            // One shared handler for the whole canvas rather than a PreviewMouseLeftButtonDown
            // closure per marker/line - it's a routed (bubbling) event, so this catches clicks from
            // whichever marker/line was actually hit, identified by its DataContext (see
            // AddPoint/AddRoutePolyline). Tooltips are built eagerly at creation for both markers
            // and route lines (see AddPoint/AddRoutePolyline), so there's no equivalent shared
            // ToolTipOpening handler.
            MapCanvas.PreviewMouseLeftButtonDown += MapCanvas_MarkerOrLineClicked;

        }

        // Private funcs
        private void MapViewLoaded(object sender, RoutedEventArgs e)
        {
            LoadData();
        }

        private void LoadData()
        {
            //Auto zoom in to the max height
            if (MapCanvas.ActualHeight == 0)
                return;

            ClearChildren();
            CacheBrushes();

            // If an airport is provided, add a marker and focus
            if (Airport != null)
            {
                AddPoint(Airport);
            }

            // If multiple airports are provided, add them
            if (Airports != null)
            {
                foreach (Core.Models.AirportModels.Airport airport in Airports)
                {
                    AddPoint(airport, SetSecondaryAirports ? true : false);
                }
            }

            // If routes are provided, plot each route's airports and connecting line
            if (Routes != null)
            {
                List<Core.Models.RouteModels.Route> routeList = Routes
                    .Cast<Core.Models.RouteModels.Route>()
                    .Where(route => route?.Origin != null && route.Destination != null)
                    .ToList();

                foreach (Core.Models.AirportModels.Airport airport in routeList
                    .SelectMany(route => new[] { route.Origin, route.Destination })
                    .Distinct())
                {
                    AddPoint(airport);
                }

                foreach (Core.Models.RouteModels.Route route in routeList)
                {
                    AddLine(route);
                }
            }

            // A route that is only being considered: its two airports, a dashed line, framed on screen.
            if (PreviewRoute?.Origin != null && PreviewRoute.Destination != null)
            {
                AddPoint(PreviewRoute.Origin);
                AddPoint(PreviewRoute.Destination);
                AddLine(PreviewRoute.Origin.Coordinates, PreviewRoute.Destination.Coordinates, null, dashed: true);
                FocusOnBounds(new[] { PreviewRoute.Origin.Coordinates, PreviewRoute.Destination.Coordinates });
            }

            // Make sure the map still fully covers the viewport (e.g. on first load before any
            // Focus call has run) and that the translate is valid for the current viewport size.
            EnforceMinZoom();
            ClampTranslate();
        }

        private void CacheBrushes()
        {
            _accentBrush = (Brush)FindResource("AccentBrush");
            _secondaryBrush = (Brush)FindResource("SecondaryBrush");
            _redTransparentBrush = (Brush)FindResource("RedTransparentBackgroundBrush");
            _blueTransparentBrush = (Brush)FindResource("BlueTransparentBackgroundBrush");

            if (_markerBrushByTier == null)
            {
                _markerBrushByTier = new Dictionary<Core.Enums.AirportSize, Brush>
                {
                    { Core.Enums.AirportSize.Smallest, TierBrush("AccentColorD10") },
                    { Core.Enums.AirportSize.VerySmall, TierBrush("AccentColorD10") },
                    { Core.Enums.AirportSize.Small, _accentBrush },
                    { Core.Enums.AirportSize.Medium, _accentBrush },
                    { Core.Enums.AirportSize.Large, _accentBrush },
                    { Core.Enums.AirportSize.VeryLarge, TierBrush("AccentColorL10") },
                    { Core.Enums.AirportSize.Largest, TierBrush("AccentColorL10") },
                };
            }
        }

        private Brush TierBrush(string colorResourceKey)
        {
            var brush = new SolidColorBrush((Color)FindResource(colorResourceKey));
            brush.Freeze();
            return brush;
        }

        private void MapView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (MapCanvas.ActualWidth == 0 || MapCanvas.ActualHeight == 0)
                return;

            // If the viewport grew, the current zoom might no longer cover it; bump it up to the new
            // floor before re-clamping the translate, so no non-map area is ever revealed on resize.
            EnforceMinZoom();
            ClampTranslate();
        }

        /// <summary>
        /// The zoom level below which the map's fixed-size content would no longer cover the current
        /// viewport on at least one axis. Always at least <see cref="AbsoluteMinZoom"/>.
        /// </summary>
        private double GetMinZoom()
        {
            double viewWidth = ActualWidth > 0 ? ActualWidth : MapWidth;
            double viewHeight = ActualHeight > 0 ? ActualHeight : MapHeight;

            double coverZoom = Math.Max(viewWidth / MapWidth, viewHeight / MapHeight);

            return Math.Max(AbsoluteMinZoom, coverZoom);
        }

        /// <summary>
        /// Bumps the current zoom up to <see cref="GetMinZoom"/> if it has fallen below it (e.g. after
        /// the viewport grew). Never zooms out.
        /// </summary>
        private void EnforceMinZoom()
        {
            double minZoom = GetMinZoom();

            if (MapScaleTransform.ScaleX < minZoom)
            {
                MapScaleTransform.ScaleX = minZoom;
                MapScaleTransform.ScaleY = minZoom;
                UpdatePointSizes();
            }
        }

        #region MouseTracking
        private void MapCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Check if user is allowed to control the map
            if (!IsControllable)
                return;

            double oldScale = MapScaleTransform.ScaleX;
            double zoom = e.Delta > 0 ? ZoomFactor : 1 / ZoomFactor;
            double newScale = oldScale * zoom;

            if (newScale < GetMinZoom() || newScale > MaxZoom) return;

            // Canvas-local point under the cursor, read while the old scale/translate are still in effect.
            Point canvasPoint = e.GetPosition(MapCanvas);

            MapScaleTransform.ScaleX = newScale;
            MapScaleTransform.ScaleY = newScale;

            // Shift the translate by exactly how far the cursor's canvas point moved due to the scale
            // change, so it stays fixed under the cursor. Expressed as a delta from the current translate
            // rather than an absolute position, so it holds regardless of where MapCanvas is laid out
            // relative to the control (e.g. any centering offset from its parent panel).
            MapTranslateTransform.X -= canvasPoint.X * (newScale - oldScale);
            MapTranslateTransform.Y -= canvasPoint.Y * (newScale - oldScale);

            ClampTranslate();

            UpdatePointSizes();
        }

        private void MapCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // Check if user is allowed to control the map
            if (!IsControllable)
                return;

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                isPanning = true;
                panStart = e.GetPosition(this);
                MapCanvas.CaptureMouse();
            }
        }

        private void MapCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            // Check if user is allowed to control the map
            if (!IsControllable)
                return;

            if (isPanning)
            {
                Point current = e.GetPosition(this);
                double offsetX = current.X - panStart.X;
                double offsetY = current.Y - panStart.Y;

                MapTranslateTransform.X += offsetX;
                MapTranslateTransform.Y += offsetY;

                ClampTranslate();

                panStart = current;
            }
        }

        /// <summary>
        /// Shared click handler for every airport marker and route line, identified by the DataContext
        /// set on it in AddPoint/AddRoutePolyline. Preview + Handled so this fires (and suppresses)
        /// before MapCanvas's own bubbling MouseDown handler, which would otherwise also start a pan
        /// on the same click.
        /// </summary>
        private void MapCanvas_MarkerOrLineClicked(object sender, MouseButtonEventArgs e)
        {
            if (!(e.OriginalSource is FrameworkElement element))
                return;

            if (element.DataContext is Core.Models.AirportModels.Airport airport)
            {
                e.Handled = true;

                if (AirportClickCommand != null && AirportClickCommand.CanExecute(airport))
                    AirportClickCommand.Execute(airport);
            }
            else if (element.DataContext is Core.Models.RouteModels.Route route)
            {
                e.Handled = true;

                if (RouteClickCommand != null && RouteClickCommand.CanExecute(route))
                    RouteClickCommand.Execute(route);
            }
        }

        private void MapCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            // Check if user is allowed to control the map
            if (!IsControllable)
                return;

            if (isPanning)
            {
                isPanning = false;
                MapCanvas.ReleaseMouseCapture();
            }
        }
        #endregion

        private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is MapView control)
            {
                // Redraw not just when the DP itself is reassigned to a different view/object, but
                // also when the CURRENT view's own contents change - e.g. a ViewModel calling
                // Refresh() after re-evaluating an IsActive filter. Without this, that kind of update
                // silently had no visual effect: the DP value never changed, so LoadData() never re-ran.
                if (e.OldValue is INotifyCollectionChanged oldCollection)
                    oldCollection.CollectionChanged -= control.OnBoundCollectionChanged;

                if (e.NewValue is INotifyCollectionChanged newCollection)
                    newCollection.CollectionChanged += control.OnBoundCollectionChanged;

                control.LoadData();

                if(control.Airport != null)
                {
                    control.FocusOnCoordinate(control.Airport.Coordinates, 7);
                }
                else if (control.Routes != null)
                {
                    control.FocusOnRoutes();
                }
            }
        }

        private void OnBoundCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            LoadData();
        }

        private void FocusOnRoutes()
        {
            if (Routes == null)
                return;

            List<Coordinates> coordinates = Routes
                .Cast<Core.Models.RouteModels.Route>()
                .Where(route => route?.Origin != null && route.Destination != null)
                .SelectMany(route => new[] { route.Origin.Coordinates, route.Destination.Coordinates })
                .ToList();

            if (coordinates.Count == 0)
                return;

            FocusOnBounds(coordinates);
        }

        /// <summary>
        /// Keeps the map's translate within the range where its edges never pull back past the
        /// viewport's edges (i.e. no empty space is revealed above/below/left/right of the map).
        /// If the map content is smaller than the viewport at the current zoom, it's kept fully
        /// inside the viewport instead.
        /// </summary>
        private void ClampTranslate()
        {
            double scale = MapScaleTransform.ScaleX;
            double contentWidth = MapWidth * scale;
            double contentHeight = MapHeight * scale;

            double viewWidth = ActualWidth > 0 ? ActualWidth : MapWidth;
            double viewHeight = ActualHeight > 0 ? ActualHeight : MapHeight;

            double minX = Math.Min(0, viewWidth - contentWidth);
            double maxX = Math.Max(0, viewWidth - contentWidth);
            MapTranslateTransform.X = Math.Min(maxX, Math.Max(minX, MapTranslateTransform.X));

            double minY = Math.Min(0, viewHeight - contentHeight);
            double maxY = Math.Max(0, viewHeight - contentHeight);
            MapTranslateTransform.Y = Math.Min(maxY, Math.Max(minY, MapTranslateTransform.Y));
        }

        private void UpdatePointSizes()
        {
            // MapCanvas's RenderTransform scales every child uniformly, including markers - so a
            // constant local Width/Height (as this used to set) actually renders bigger and bigger as
            // zoom increases, growing at exactly the same rate as the on-screen distance between
            // markers. That's why zooming in never used to reduce overlap: both grew together. Sizing
            // inversely to the current zoom keeps the *rendered* size constant instead, so only the
            // separation grows with zoom and overlap actually decreases.
            double scale = MapScaleTransform.ScaleX;
            double strokeThickness = MarkerStrokeThickness / scale;

            foreach (UIElement child in MapCanvas.Children)
            {
                if (child is Ellipse ellipse)
                {
                    // DataContext is the marker's Airport (see AddPoint) when one is known, giving its
                    // size-tier target diameter; otherwise fall back to the flat default. Uid marks
                    // secondary rings (see AddPoint) so they get the dot size plus their ring offset,
                    // not just the dot size like the primary dot itself.
                    Core.Models.AirportModels.Airport airport = ellipse.DataContext as Core.Models.AirportModels.Airport;
                    double targetSize = GetTargetMarkerScreenSize(airport);

                    if (ellipse.Uid == "ring")
                        targetSize += GetRingOffset(airport);

                    double markerSize = targetSize / scale;

                    ellipse.Width = markerSize;
                    ellipse.Height = markerSize;
                    ellipse.StrokeThickness = strokeThickness;

                    // Keep markers centered after resizing
                    Tuple<double, double> coords = (Tuple<double, double>)ellipse.Tag;
                    double x = (coords.Item2 + 180) * (MapWidth / 360);
                    double y = (90 - coords.Item1) * (MapHeight / 180);

                    Canvas.SetLeft(ellipse, x - markerSize / 2);
                    Canvas.SetTop(ellipse, y - markerSize / 2);
                }
                else if (child is Polyline line && line.Uid == "routeLine")
                {
                    // Same constant-on-screen-size treatment as the marker dots above - without this,
                    // the visible route stroke scaled with MapCanvas's RenderTransform like everything
                    // else, so it grew/shrank relative to zoom instead of staying a fixed width like
                    // the airport icons do.
                    line.StrokeThickness = RouteLineScreenSize / scale;
                }
                else if (child is Polyline hitArea && hitArea.DataContext is Core.Models.RouteModels.Route)
                {
                    // The invisible hit-area polyline (identified by its Route DataContext, set only on
                    // this one - see AddRoutePolyline) needs the same correction so it stays wider
                    // than the visible line at every zoom level, not just the zoom it was created at.
                    hitArea.StrokeThickness = RouteHitAreaScreenSize / scale;
                }
            }
        }

        /// <summary>
        /// Builds a tooltip matching the app's visual language, with the two given lines stacked
        /// instead of one long string - a bold "headline" row (codes/route name) over a dimmer detail
        /// row (airport/owner name). The chrome (background/border/rounded corners) comes from the
        /// app-wide implicit ToolTip style in Style.xaml; see AppTooltip, which every other tooltip in
        /// the app now shares too instead of each view rebuilding this from scratch.
        /// </summary>
        private ToolTip CreateTooltip(string headline, string detail) => AppTooltip.Build(headline, detail);

        /// <summary>
        /// Finds the latitude at which the straight line from <paramref name="start"/> to
        /// <paramref name="end"/> crosses the given antimeridian edge (+180 or -180), by linearly
        /// interpolating latitude against longitude with the end longitude "unwrapped" past the seam
        /// so the interpolation fraction stays well-defined.
        /// </summary>
        private static double CalculateCrossingLatitude(Coordinates start, Coordinates end, double edgeLongitude, double unwrappedEndLongitude)
        {
            double fraction = (edgeLongitude - start.Longitude) / (unwrappedEndLongitude - start.Longitude);
            return start.Latitude + fraction * (end.Latitude - start.Latitude);
        }

        // Public funcs
        public void ClearChildren()
        {
            // Remove all marker (Ellipse) and route (Polyline) elements from the MapCanvas children
            var markersAndLines = MapCanvas.Children.OfType<Shape>()
                .Where(shape => shape is Ellipse || shape is Polyline)
                .ToList();

            foreach (var shape in markersAndLines)
            {
                MapCanvas.Children.Remove(shape);
            }
        }

        public void AddPoint(Coordinates coordinates)
        {
            AddPoint(coordinates, false, null);
        }

        public void AddPoint(Coordinates coordinates, bool isSecondary)
        {
            AddPoint(coordinates, isSecondary, null);
        }

        /// <summary>
        /// Plots an airport marker with a hover tooltip (IATA/ICAO + name) and, if
        /// <see cref="AirportClickCommand"/> is bound, a click handler.
        /// </summary>
        public void AddPoint(Core.Models.AirportModels.Airport airport, bool isSecondary = false)
        {
            if (airport == null)
                return;

            AddPoint(airport.Coordinates, isSecondary, airport);
        }

        private void AddPoint(Coordinates coordinates, bool isSecondary, Core.Models.AirportModels.Airport airport)
        {
            if (coordinates == null)
                return;

            if (MapCanvas.ActualWidth == 0 || MapCanvas.ActualHeight == 0)
                return;

            // Console.WriteLine($"{MapCanvas.ActualWidth}, {MapCanvas.ActualHeight}");

            // Scale factors based on the canvas size and map size
            double scaleX = MapWidth / 360;
            double scaleY = MapHeight / 180;

            // Convert lat/lon to map coordinates (scaled by the map dimensions)
            double x = (coordinates.Longitude + 180) * scaleX;
            double y = (90- coordinates.Latitude) * scaleY;

            // Create a marker, sized (per airport size tier if known) so it renders at a constant
            // on-screen size regardless of the current zoom (see UpdatePointSizes, which keeps it
            // that way as zoom changes).
            double currentScale = MapScaleTransform.ScaleX;
            double targetScreenSize = GetTargetMarkerScreenSize(airport);
            double baseSize = targetScreenSize / currentScale;

            // isSecondary always wins on color (e.g. AirportView's destination markers); otherwise
            // color by size tier if we have an airport to look one up for, else the flat default.
            Brush fill;
            if (isSecondary)
                fill = _secondaryBrush;
            else if (airport != null && _markerBrushByTier.TryGetValue(airport.PassengerSize, out Brush tierBrush))
                fill = tierBrush;
            else
                fill = _accentBrush;

            Brush stroke = isSecondary ? _blueTransparentBrush : _redTransparentBrush;

            Ellipse point = new Ellipse
            {
                Width = baseSize,
                Height = baseSize,
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = MarkerStrokeThickness / currentScale
            };

            // Add to Canvas and position it
            MapCanvas.Children.Add(point);
            Canvas.SetLeft(point, x - point.Width / 2);
            Canvas.SetTop(point, y - point.Height / 2);

            // Set Z-Index to ensure markers are on top
            Panel.SetZIndex(point, 10);

            // Store the ellipse in a list for later updates on zoom
            point.Tag = new Tuple<double, double>(coordinates.Latitude, coordinates.Longitude);

            if (airport != null)
            {
                // DataContext identifies this marker to the shared MapCanvas-level click handler (see
                // the constructor) - one handler for the whole canvas instead of a closure allocated
                // per marker, which mattered for a map with thousands of airports.
                point.DataContext = airport;

                // Built eagerly, same as route tooltips (see AddRoutePolyline) - the lazy
                // build-on-hover path (via ToolTipOpening) reliably rendered as a plain unstyled
                // system tooltip instead of the styled box, never fully root-caused at the WPF
                // mechanism level, so eager assignment sidesteps it entirely. This does mean a full
                // ToolTip object graph gets built per airport on every LoadData() pass rather than
                // only for ones actually hovered - accepted tradeoff after the lazy path proved
                // unreliable; revisit if this map's airport count causes a measurable load stutter.
                point.ToolTip = CreateTooltip($"{airport.IATA} / {airport.ICAO}", airport.Name);
                point.Cursor = Cursors.Hand;

                // Secondary ring for tiers that have one (VeryLarge/Largest) - a separate, larger,
                // unfilled ring behind the dot rather than growing the dot itself.
                double ringOffset = GetRingOffset(airport);

                if (ringOffset > 0)
                {
                    double ringSize = (targetScreenSize + ringOffset) / currentScale;

                    Ellipse ring = new Ellipse
                    {
                        Width = ringSize,
                        Height = ringSize,
                        Fill = Brushes.Transparent,
                        Stroke = stroke,
                        StrokeThickness = MarkerStrokeThickness / currentScale,
                        // Marks this as a ring (rather than a primary dot) for UpdatePointSizes, which
                        // otherwise can't tell the two apart - both are just Ellipses with an Airport
                        // DataContext.
                        Uid = "ring",
                        DataContext = airport,
                        ToolTip = CreateTooltip($"{airport.IATA} / {airport.ICAO}", airport.Name),
                        Cursor = Cursors.Hand
                    };

                    MapCanvas.Children.Add(ring);
                    Canvas.SetLeft(ring, x - ring.Width / 2);
                    Canvas.SetTop(ring, y - ring.Height / 2);
                    Panel.SetZIndex(ring, 9); // Behind the dot (10), still above route lines (5)
                    ring.Tag = new Tuple<double, double>(coordinates.Latitude, coordinates.Longitude);
                }
            }
        }

        /// <summary>
        /// The on-screen diameter a marker's primary dot should render at, given its airport's size
        /// tier if known.
        /// </summary>
        private double GetTargetMarkerScreenSize(Core.Models.AirportModels.Airport airport)
        {
            if (airport != null && _markerSizeByTier.TryGetValue(airport.PassengerSize, out double tierSize))
                return tierSize;

            return MarkerScreenSize;
        }

        /// <summary>
        /// How much bigger than the dot a secondary ring should be for this airport's size tier, or 0
        /// if that tier doesn't get a ring.
        /// </summary>
        private double GetRingOffset(Core.Models.AirportModels.Airport airport)
        {
            if (airport != null && _markerRingOffsetByTier.TryGetValue(airport.PassengerSize, out double offset))
                return offset;

            return 0;
        }

        public void AddLine(Coordinates start, Coordinates end)
        {
            AddLine(start, end, null);
        }

        /// <summary>
        /// Draws a route's great-circle line with a hover tooltip (route name + owner) and, if
        /// <see cref="RouteClickCommand"/> is bound, a click handler.
        /// </summary>
        public void AddLine(Core.Models.RouteModels.Route route)
        {
            if (route?.Origin == null || route.Destination == null)
                return;

            AddLine(route.Origin.Coordinates, route.Destination.Coordinates, route);
        }

        private void AddLine(Coordinates start, Coordinates end, Core.Models.RouteModels.Route route, bool dashed = false)
        {
            if (start == null || end == null)
                return;

            if (MapCanvas.ActualWidth == 0 || MapCanvas.ActualHeight == 0)
                return;

            // Interpolate along the great-circle path between the two points (in real lat/lon space)
            // rather than drawing a straight line in projected space, so the route follows the actual
            // shortest path over the globe.
            List<Coordinates> path = InterpolateGreatCircle(start, end, GreatCircleSegments);

            // Projected once as a whole route (one Polyline, one hit-area Polyline, one tooltip) rather
            // than as GreatCircleSegments separate Line pairs each with their own eagerly-built tooltip
            // - with 32 segments per route, that was up to 64 elements and 32 duplicate tooltips (all
            // showing the same text) for a single route, which added up fast across a full route list
            // and was a major contributor to the map's load time and to UpdatePointSizes' per-zoom cost
            // (which walks every child). Split into more than one sub-path only where the route actually
            // crosses the antimeridian (rare) - a Polyline can't jump across the map in one straight
            // segment, so that seam still needs a break.
            foreach (PointCollection subPath in BuildProjectedSubPaths(path))
                AddRoutePolyline(subPath, route, dashed);
        }

        /// <summary>
        /// Projects a great-circle path (real lat/lon space) into map-canvas space, split into separate
        /// point sequences wherever the path crosses the -180/180 antimeridian, since a single Polyline
        /// can't jump straight across the map at that seam.
        /// </summary>
        private List<PointCollection> BuildProjectedSubPaths(List<Coordinates> path)
        {
            double scaleX = MapWidth / 360;
            double scaleY = MapHeight / 180;

            Point Project(Coordinates c) => new Point((c.Longitude + 180) * scaleX, (90 - c.Latitude) * scaleY);

            List<PointCollection> subPaths = new List<PointCollection>();
            PointCollection current = new PointCollection { Project(path[0]) };

            for (int i = 0; i < path.Count - 1; i++)
            {
                Coordinates start = path[i];
                Coordinates end = path[i + 1];
                double rawDeltaLongitude = end.Longitude - start.Longitude;

                if (Math.Abs(rawDeltaLongitude) > 180)
                {
                    // Crossing eastward (e.g. 179 -> -179) wraps through +180; crossing westward
                    // (e.g. -179 -> 179) wraps through -180. Unwrap the end longitude past the seam so
                    // the crossing latitude can be found by straightforward linear interpolation.
                    bool crossingEast = rawDeltaLongitude < 0;
                    double edgeLongitude = crossingEast ? 180 : -180;
                    double unwrappedEndLongitude = crossingEast ? end.Longitude + 360 : end.Longitude - 360;

                    double crossingLatitude = CalculateCrossingLatitude(start, end, edgeLongitude, unwrappedEndLongitude);
                    double crossY = (90 - crossingLatitude) * scaleY;

                    double startSideEdgeX = crossingEast ? MapWidth : 0;
                    double endSideEdgeX = crossingEast ? 0 : MapWidth;

                    current.Add(new Point(startSideEdgeX, crossY));
                    subPaths.Add(current);

                    current = new PointCollection { new Point(endSideEdgeX, crossY) };
                }

                current.Add(Project(end));
            }

            subPaths.Add(current);
            return subPaths;
        }

        /// <summary>
        /// Returns <paramref name="segments"/> + 1 points, including <paramref name="start"/> and
        /// <paramref name="end"/>, evenly spaced along the great-circle path between them via
        /// spherical interpolation (slerp).
        /// </summary>
        private static List<Coordinates> InterpolateGreatCircle(Coordinates start, Coordinates end, int segments)
        {
            double lat1 = start.Latitude * Math.PI / 180.0;
            double lon1 = start.Longitude * Math.PI / 180.0;
            double lat2 = end.Latitude * Math.PI / 180.0;
            double lon2 = end.Longitude * Math.PI / 180.0;

            // Central angle between the two points (haversine formula).
            double deltaLat = lat2 - lat1;
            double deltaLon = lon2 - lon1;
            double haversine = Math.Pow(Math.Sin(deltaLat / 2), 2) + Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(deltaLon / 2), 2);
            double angularDistance = 2 * Math.Asin(Math.Min(1, Math.Sqrt(haversine)));

            List<Coordinates> points = new List<Coordinates>(segments + 1);

            // Coincident points, and antipodal points (where the great circle is undefined), fall back
            // to plain lat/lon interpolation rather than dividing by zero below.
            if (angularDistance < 1e-9 || Math.Abs(Math.PI - angularDistance) < 1e-6)
            {
                for (int i = 0; i <= segments; i++)
                {
                    double f = (double)i / segments;
                    points.Add(new Coordinates(
                        start.Latitude + (end.Latitude - start.Latitude) * f,
                        start.Longitude + (end.Longitude - start.Longitude) * f));
                }

                return points;
            }

            for (int i = 0; i <= segments; i++)
            {
                double fraction = (double)i / segments;

                double a = Math.Sin((1 - fraction) * angularDistance) / Math.Sin(angularDistance);
                double b = Math.Sin(fraction * angularDistance) / Math.Sin(angularDistance);

                double x = a * Math.Cos(lat1) * Math.Cos(lon1) + b * Math.Cos(lat2) * Math.Cos(lon2);
                double y = a * Math.Cos(lat1) * Math.Sin(lon1) + b * Math.Cos(lat2) * Math.Sin(lon2);
                double z = a * Math.Sin(lat1) + b * Math.Sin(lat2);

                double interpolatedLat = Math.Atan2(z, Math.Sqrt(x * x + y * y)) * 180.0 / Math.PI;
                double interpolatedLon = Math.Atan2(y, x) * 180.0 / Math.PI;

                points.Add(new Coordinates(interpolatedLat, interpolatedLon));
            }

            return points;
        }

        /// <summary>
        /// Draws one visible route Polyline covering a full sub-path. If <paramref name="route"/> is
        /// given, also overlays an invisible, wider Polyline sharing the same points purely for
        /// hover/click hit-testing and a single tooltip - the visible stroke is thinner than a
        /// comfortable hover/click target.
        /// </summary>
        private void AddRoutePolyline(PointCollection points, Core.Models.RouteModels.Route route, bool dashed = false)
        {
            if (points.Count < 2)
                return;

            double currentScale = MapScaleTransform.ScaleX;

            Polyline line = new Polyline
            {
                Points = points,
                Stroke = dashed ? _accentBrush : _redTransparentBrush,
                // Sized inversely to zoom, same as marker dots, so it renders at a constant on-screen
                // width instead of scaling with MapCanvas's RenderTransform (see UpdatePointSizes,
                // which keeps it that way as zoom changes). Uid marks it as the visible line so
                // UpdatePointSizes can tell it apart from the invisible hit-area polyline below, which
                // intentionally keeps a fixed local thickness for hit-testing.
                StrokeThickness = RouteLineScreenSize / currentScale,
                Uid = "routeLine"
            };
            if (dashed)
                line.StrokeDashArray = new DoubleCollection { 4, 3 };

            MapCanvas.Children.Add(line);
            Panel.SetZIndex(line, 5);  // Lower value than ellipses

            if (route != null)
            {
                Polyline hitArea = new Polyline
                {
                    // Shared, not cloned - never mutated after creation, so both Polylines can safely
                    // reference the same PointCollection instance.
                    Points = points,
                    Stroke = Brushes.Transparent,
                    // Sized inversely to zoom, same as the visible line, so it stays a constant
                    // on-screen width instead of scaling with MapCanvas's RenderTransform - a fixed
                    // local value here (as this used to be) meant it grew/shrank proportionally with
                    // zoom while the visible line stayed constant, so at typical viewing zoom the hit
                    // area ended up thinner than the very line it's supposed to cover, and hovers
                    // mostly missed it. Kept in sync on zoom by UpdatePointSizes().
                    StrokeThickness = RouteHitAreaScreenSize / currentScale,
                    // Built eagerly - see AddPoint for why markers (and now routes too) build their
                    // styled tooltip up front rather than lazily on hover.
                    ToolTip = CreateTooltip(route.Name, route.Owner.Name),
                    Cursor = Cursors.Hand,
                    // Identifies this polyline to the shared MapCanvas-level click handler (see the
                    // constructor) instead of allocating a closure per sub-path.
                    DataContext = route
                };

                MapCanvas.Children.Add(hitArea);
                Panel.SetZIndex(hitArea, 5);
            }
        }

        public void FocusOnCoordinate(Coordinates target)
        {
            // Use the current zoomlevel
            FocusOnCoordinate(target, MapScaleTransform.ScaleX);
        }

        public void FocusOnCoordinate(Coordinates target, double zoomlevel)
        {
            if (MapCanvas.ActualWidth == 0 || MapCanvas.ActualHeight == 0)
                return;

            // Never allow a caller-requested zoom to drop below what's needed to cover the viewport.
            double clampedZoom = Math.Max(GetMinZoom(), Math.Min(MaxZoom, zoomlevel));

            double scaleX = MapWidth / 360;
            double scaleY = MapHeight / 180;

            // Convert coordinates to map positions
            double x = (target.Longitude + 180) * scaleX;
            double y = (90 - target.Latitude) * scaleY;

            MapScaleTransform.ScaleX = clampedZoom;
            MapScaleTransform.ScaleY = clampedZoom;

            // Get the size of the visible map area
            double viewWidth = ActualWidth > 0 ? ActualWidth : 300;   // Default to 300 if not set
            double viewHeight = ActualHeight > 0 ? ActualHeight : 300; // Default to 300 if not set

            // Calculate new translation to center the target
            MapTranslateTransform.X = (viewWidth / 2) - (x * clampedZoom);
            MapTranslateTransform.Y = (viewHeight / 2) - (y * clampedZoom);

            ClampTranslate();

            // Make sure to update the marker sizes
            UpdatePointSizes();
        }

        /// <summary>
        /// Centers and zooms the map so every one of the given coordinates is visible.
        /// </summary>
        public void FocusOnBounds(IEnumerable<Coordinates> points)
        {
            List<Coordinates> coordinates = points?.ToList();

            if (coordinates == null || coordinates.Count == 0)
                return;

            if (MapCanvas.ActualWidth == 0 || MapCanvas.ActualHeight == 0)
                return;

            double minLatitude = coordinates.Min(c => c.Latitude);
            double maxLatitude = coordinates.Max(c => c.Latitude);
            double minLongitude = coordinates.Min(c => c.Longitude);
            double maxLongitude = coordinates.Max(c => c.Longitude);

            Coordinates center = new Coordinates((minLatitude + maxLatitude) / 2, (minLongitude + maxLongitude) / 2);

            double scaleX = MapWidth / 360;
            double scaleY = MapHeight / 180;

            double spanWidth = (maxLongitude - minLongitude) * scaleX;
            double spanHeight = (maxLatitude - minLatitude) * scaleY;

            double viewWidth = ActualWidth > 0 ? ActualWidth : 300;
            double viewHeight = ActualHeight > 0 ? ActualHeight : 300;

            // Zoom that would fit the bounding box exactly on each axis; a single point has no span, so fall back to MaxZoom on that axis.
            double zoomX = spanWidth > 0 ? viewWidth / spanWidth : MaxZoom;
            double zoomY = spanHeight > 0 ? viewHeight / spanHeight : MaxZoom;

            // Fit the tighter axis, with padding so markers aren't flush against the edge.
            double zoom = Math.Min(zoomX, zoomY) * 0.85;
            zoom = Math.Max(GetMinZoom(), Math.Min(MaxZoom, zoom));

            // FocusOnCoordinate re-clamps to GetMinZoom() as well, so the map still fully covers the
            // viewport even for a tight cluster of points where the padded fit-zoom above would undershoot.
            FocusOnCoordinate(center, zoom);
        }

        /// <summary>
        /// Raised when a property changes to notify bindings.
        /// </summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Triggers the <see cref="PropertyChanged"/> event.
        /// </summary>
        /// <param name="propertyName">The name of the property that changed.</param>
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

    }
}
