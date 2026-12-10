using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// Management &gt; Service: the player's service levels side by side. Edits are a draft until Save, so
    /// leaving the page drops them.
    /// </summary>
    public class ServiceViewModel : _BaseViewModel
    {
        private readonly IServiceLevelService _serviceLevels = new ServiceLevelService();
        private readonly Airline _player;

        /// <summary>What Save did or why it refused, or that there is something to save.</summary>
        public string StatusText { get; private set; }

        public IReadOnlyList<ServiceColumnViewModel> Levels { get; private set; }

        /// <summary>The row labels of the catering block, in the order of each column's cells.</summary>
        public IReadOnlyList<string> CabinLabels { get; }

        public ICommand SaveCommand { get; }

        public ServiceViewModel()
        {
            _player = GameData.Instance.UserData.Airline;

            SaveCommand = new RelayCommand(Save);
            CabinLabels = CabinClassInfo.ConfigOrder.Select(CabinClassInfo.Label).ToList();

            LoadLevels();
        }

        private void LoadLevels()
        {
            Levels = _player.ServiceLevels
                .Select(l => new ServiceColumnViewModel(_serviceLevels, _player, l, () => SetStatus("Unsaved changes")))
                .ToList();

            OnPropertyChanged(nameof(Levels));
        }

        private void Save()
        {
            OperationResult result = _serviceLevels.Save(_player, Levels.Select(l => l.ToServiceLevel()).ToList());

            if (!result.Success)
            {
                SetStatus(result.Reason);
                return;
            }

            // Rebuilt, so the columns show what was stored (names are trimmed)
            LoadLevels();
            SetStatus("Saved");
        }

        private void SetStatus(string text)
        {
            StatusText = text;
            OnPropertyChanged(nameof(StatusText));
        }
    }
}
