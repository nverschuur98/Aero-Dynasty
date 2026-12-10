using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Management;

namespace AeroDynasty.Views.Management
{
    /// <summary>
    /// Interaction logic for FinanceView.xaml. The table itself is the shared StatementTable control
    /// (AeroDynasty.WPF/Views/Shared); this only keeps its data fresh while the page is on screen.
    /// </summary>
    public partial class FinanceView : UserControl
    {
        public FinanceView()
        {
            InitializeComponent();

            Loaded += FinanceView_Loaded;
            Unloaded += FinanceView_Unloaded;
        }

        // Subscribed only while on screen - GameState.Instance is an app-lifetime singleton.
        private void FinanceView_Loaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;
        }

        private void FinanceView_Unloaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged -= GameState_PropertyChanged;
        }

        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GameState.CurrentDate) && DataContext is FinanceViewModel viewModel)
                viewModel.Refresh();
        }
    }
}
