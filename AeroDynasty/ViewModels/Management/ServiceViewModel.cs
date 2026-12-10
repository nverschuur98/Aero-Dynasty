using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Management.Popup;
using AeroDynasty.ViewModels.Shared;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// Management &gt; Service: the player's service levels side by side. Edits are a draft until Save, so
    /// leaving the page drops them. What the popups do (create, delete, move routes) is stored at once and
    /// leaves the other columns' drafts alone.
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

        /// <summary>A route clicked in the routes popup. Bubbles up, since its page is in another section.</summary>
        public event Action<Route> RouteOpenRequest;

        public ICommand SaveCommand { get; }
        public ICommand NewLevelCommand { get; }

        public ServiceViewModel()
        {
            _player = GameData.Instance.UserData.Airline;

            SaveCommand = new RelayCommand(Save);
            NewLevelCommand = new RelayCommand(OpenNewLevel);
            CabinLabels = CabinClassInfo.ConfigOrder.Select(CabinClassInfo.Label).ToList();

            LoadLevels();
        }

        // One column per stored level. With keepDrafts, a level that already has a column keeps it, unsaved
        // edits and all; without, every column is rebuilt from what is stored.
        private void LoadLevels(bool keepDrafts = false)
        {
            Levels = _player.ServiceLevels
                .Select(l => (keepDrafts ? Levels.FirstOrDefault(c => c.Id == l.Id) : null)
                    ?? new ServiceColumnViewModel(_serviceLevels, _player, l, () => SetStatus("Unsaved changes"),
                        OpenRoutes, OpenDelete))
                .ToList();

            OnPropertyChanged(nameof(Levels));
        }

        private void OpenRoutes(ServiceColumnViewModel column)
        {
            ServiceLevel level = _player.GetServiceLevel(column.Id);

            ModalService.Instance.Show($"Assigned routes: {level.Name}",
                new ServiceRoutesPopupViewModel(_serviceLevels, _player, level, RefreshRouteCounts,
                    () => Levels.Any(c => c.HasChanges), route => RouteOpenRequest?.Invoke(route)));
        }

        private void OpenNewLevel()
        {
            // Copies the column as it stands, so the new level starts with what the player is looking at
            ModalService.Instance.Show("New service level",
                new NewServiceLevelPopupViewModel(_serviceLevels, _player,
                    source => Levels.First(c => c.Id == source.Id).ToServiceLevel(),
                    () => LoadLevels(true)));
        }

        private void OpenDelete(ServiceColumnViewModel column)
        {
            ModalService.Instance.Show("Delete service level",
                new DeleteServiceLevelPopupViewModel(_serviceLevels, _player, _player.GetServiceLevel(column.Id), () =>
                {
                    LoadLevels(true);
                    RefreshRouteCounts();
                }));
        }

        private void RefreshRouteCounts()
        {
            foreach (ServiceColumnViewModel column in Levels)
                column.RefreshRouteCount();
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
