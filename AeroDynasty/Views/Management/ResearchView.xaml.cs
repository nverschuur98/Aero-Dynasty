using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Management;

namespace AeroDynasty.Views.Management
{
    /// <summary>
    /// Interaction logic for ResearchView.xaml. Draws the prerequisite connectors as smooth cubic
    /// Beziers (same "curved, not straight" aesthetic as the route map) and refreshes node/point state
    /// each game tick. The connector Canvas is grabbed via its Loaded handler rather than x:Name - a
    /// named element inside Page:Wrapper's re-hosted content raises a namescope conflict.
    /// </summary>
    public partial class ResearchView : UserControl
    {
        private Canvas _connectorCanvas;

        public ResearchView()
        {
            InitializeComponent();

            Loaded += ResearchView_Loaded;
            Unloaded += ResearchView_Unloaded;
        }

        private void ResearchView_Loaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;
            DrawConnectors();
        }

        private void ResearchView_Unloaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged -= GameState_PropertyChanged;
        }

        private void ConnectorCanvas_Loaded(object sender, RoutedEventArgs e)
        {
            _connectorCanvas = sender as Canvas;
            DrawConnectors();
        }

        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GameState.CurrentDate) && DataContext is ResearchViewModel viewModel)
                viewModel.Refresh();
        }

        /// <summary>
        /// One curved connector per prerequisite edge, from the right-centre of the source node to the
        /// left-centre of the dependent node. Drawn once - prerequisite edges never change during play.
        /// </summary>
        private void DrawConnectors()
        {
            if (_connectorCanvas == null || !(DataContext is ResearchViewModel viewModel))
                return;

            _connectorCanvas.Children.Clear();

            var nodesById = viewModel.Nodes.ToDictionary(n => n.Technology.ID);

            SolidColorBrush stroke = new SolidColorBrush(Color.FromRgb(0x9E, 0x9F, 0x9D)); // LightAccentColorD30
            stroke.Freeze();

            foreach (TechNodeViewModel node in viewModel.Nodes)
            {
                foreach (string prerequisiteId in node.Technology.RequiredTechnologyIDs)
                {
                    if (!nodesById.TryGetValue(prerequisiteId, out TechNodeViewModel source))
                        continue;

                    double x1 = source.CanvasLeft + TechNodeViewModel.NodeWidth;
                    double y1 = source.CanvasTop + TechNodeViewModel.NodeHeight / 2;
                    double x2 = node.CanvasLeft;
                    double y2 = node.CanvasTop + TechNodeViewModel.NodeHeight / 2;

                    // The curve does the whole vertical y1->y2 transition just after the source node,
                    // within a little more than one inter-column gap of horizontal room; anything past
                    // that is a straight run at the target's y. So a two-column edge never bulges over
                    // the node in between: source -> curve -> straight line -> target. The slight extra
                    // room past one raw gap keeps the corners from getting sharp on the shortest edges.
                    double gap = TechNodeViewModel.ColSpacing - TechNodeViewModel.NodeWidth;
                    double curveRoom = Math.Min(gap * 1.2, Math.Max(0, x2 - x1));
                    double curveEndX = x1 + curveRoom;
                    double midX = x1 + curveRoom * 0.5;

                    PathFigure figure = new PathFigure { StartPoint = new Point(x1, y1), IsClosed = false, IsFilled = false };
                    figure.Segments.Add(new BezierSegment(
                        new Point(midX, y1),
                        new Point(midX, y2),
                        new Point(curveEndX, y2),
                        true));
                    if (curveEndX < x2)
                        figure.Segments.Add(new LineSegment(new Point(x2, y2), true));

                    PathGeometry geometry = new PathGeometry();
                    geometry.Figures.Add(figure);

                    _connectorCanvas.Children.Add(new Path
                    {
                        Data = geometry,
                        Stroke = stroke,
                        StrokeThickness = 1.5,
                        Opacity = 0.3
                    });
                }
            }
        }
    }
}
