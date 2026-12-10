using System;
using System.Collections.Generic;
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
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Routes;

namespace AeroDynasty.Views.Routes
{
    /// <summary>
    /// Interaction logic for RoutesView.xaml
    /// </summary>
    public partial class RoutesView : UserControl
    {
        public RoutesView()
        {
            InitializeComponent();

            Loaded += RoutesView_Loaded;
            Unloaded += RoutesView_Unloaded;
        }

        // Subscribed only while this page is actually on screen - GameState.Instance is a singleton
        // that lives for the whole app, so a subscription made in the constructor and never removed
        // would keep every RoutesView instance ever navigated away from alive and ticking forever.
        private void RoutesView_Loaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;
        }

        private void RoutesView_Unloaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged -= GameState_PropertyChanged;
        }

        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GameState.CurrentDate) && DataContext is RoutesViewModel viewModel)
                viewModel.Refresh();
        }
    }
}
