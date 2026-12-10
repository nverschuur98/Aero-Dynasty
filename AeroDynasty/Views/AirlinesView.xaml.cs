using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels;

namespace AeroDynasty.Views
{
    /// <summary>
    /// Interaction logic for AirlinesView.xaml - keeps the table's figures fresh while it is on screen.
    /// </summary>
    public partial class AirlinesView : UserControl
    {
        public AirlinesView()
        {
            InitializeComponent();

            Loaded += AirlinesView_Loaded;
            Unloaded += AirlinesView_Unloaded;
        }

        // Subscribed only while on screen - GameState.Instance is an app-lifetime singleton.
        private void AirlinesView_Loaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged += GameState_PropertyChanged;
        }

        private void AirlinesView_Unloaded(object sender, RoutedEventArgs e)
        {
            GameState.Instance.PropertyChanged -= GameState_PropertyChanged;
        }

        private void GameState_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GameState.CurrentDate) && DataContext is AirlinesViewModel viewModel)
                viewModel.Refresh();
        }
    }
}
