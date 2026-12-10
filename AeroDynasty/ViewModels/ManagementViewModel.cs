using System.Windows.Input;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Management;

namespace AeroDynasty.ViewModels
{
    /// <summary>
    /// Root shell for the Management section - a pure router that swaps <see cref="CurrentDetailContent"/>
    /// between the Finance, Research, Service and Maintenance pages. Same shell/list/detail shape as
    /// <see cref="AirlinersViewModel"/> (see AeroDynasty.AI/context/workflow.md).
    /// </summary>
    public class ManagementViewModel : _BaseViewModel
    {
        private _BaseViewModel _currentDetailContent;

        public _BaseViewModel CurrentDetailContent
        {
            get => _currentDetailContent;
            set
            {
                _currentDetailContent = value;
                OnPropertyChanged(nameof(CurrentDetailContent));
                OnPropertyChanged(nameof(IsFinanceActive));
                OnPropertyChanged(nameof(IsResearchActive));
                OnPropertyChanged(nameof(IsServiceActive));
                OnPropertyChanged(nameof(IsMaintenanceActive));
            }
        }

        // Sidebar highlight.
        public bool IsFinanceActive => _currentDetailContent is FinanceViewModel;
        public bool IsResearchActive => _currentDetailContent is ResearchViewModel;
        public bool IsServiceActive => _currentDetailContent is ServiceViewModel;
        public bool IsMaintenanceActive => _currentDetailContent is MaintenanceViewModel;

        public ICommand NavigateFinanceCommand { get; }
        public ICommand NavigateResearchCommand { get; }
        public ICommand NavigateServiceCommand { get; }
        public ICommand NavigateMaintenanceCommand { get; }

        public ManagementViewModel()
        {
            NavigateFinanceCommand = new RelayCommand(NavigateFinance);
            NavigateResearchCommand = new RelayCommand(NavigateResearch);
            NavigateServiceCommand = new RelayCommand(NavigateService);
            NavigateMaintenanceCommand = new RelayCommand(NavigateMaintenance);
        }

        /// <summary>Default sub-page - called by MainWindowViewModel right after construction.</summary>
        public void ShowFinance() => NavigateFinance();

        private void NavigateFinance() => CurrentDetailContent = new FinanceViewModel();

        private void NavigateResearch() => CurrentDetailContent = new ResearchViewModel();

        private void NavigateService() => CurrentDetailContent = new ServiceViewModel();

        private void NavigateMaintenance() => CurrentDetailContent = new MaintenanceViewModel();
    }
}
