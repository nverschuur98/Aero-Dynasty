using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Routes;

namespace AeroDynasty.Views.Routes
{
    /// <summary>
    /// Interaction logic for RouteView.xaml. The statistics tables are the shared StatementTable
    /// control (AeroDynasty.WPF/Views/Shared), which builds its own columns from the view model's data;
    /// this only keeps that data fresh while the page is on screen.
    /// </summary>
    public partial class RouteView : UserControl
    {
        public RouteView()
        {
            InitializeComponent();

            Loaded += RouteView_Loaded;
            Unloaded += RouteView_Unloaded;
        }

        // Subscribed only while this page is actually on screen - GameState.Instance is a singleton
        // that lives for the whole app, so a subscription made in the constructor and never removed
        // would keep every RouteView instance ever navigated away from alive and ticking forever.
        private void RouteView_Loaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;
        }

        private void RouteView_Unloaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged -= GameState_PropertyChanged;
        }

        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GameState.CurrentDate) && DataContext is RouteViewModel viewModel)
                viewModel.Refresh();
        }
    }
}
