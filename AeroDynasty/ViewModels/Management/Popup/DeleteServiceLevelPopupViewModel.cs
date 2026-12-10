using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management.Popup
{
    /// <summary>
    /// Confirms deleting a service level and asks where its routes go. For Standard it only says why that
    /// one cannot be deleted.
    /// </summary>
    public class DeleteServiceLevelPopupViewModel : _BaseViewModel
    {
        private ServiceLevel _moveTo;

        public bool IsStandard { get; }
        public bool CanDelete => !IsStandard;

        public string Question { get; }
        public string RouteCountText { get; }

        /// <summary>The levels the routes can go to.</summary>
        public IReadOnlyList<ServiceLevel> Targets { get; }

        public ServiceLevel MoveTo
        {
            get => _moveTo;
            set
            {
                // The dropdown reports null while its text is being cleared: that is not a choice
                if (value != null)
                    _moveTo = value;

                OnPropertyChanged(nameof(MoveTo));
            }
        }

        /// <summary>Why Delete refused, or null.</summary>
        public string Problem { get; private set; }

        public ICommand DeleteCommand { get; }
        public ICommand CancelCommand { get; }

        /// <param name="deleted">Invoked once the level is gone, before the popup closes.</param>
        public DeleteServiceLevelPopupViewModel(IServiceLevelService serviceLevels, Airline airline, ServiceLevel level, Action deleted)
        {
            IsStandard = level.IsStandard;
            Question = $"Delete \"{level.Name}\"? This cannot be undone.";
            RouteCountText = $"Routes on this level: {serviceLevels.GetRoutes(airline, level).Count}";

            // Standard comes first in the airline's list, so it is the suggestion
            Targets = airline.ServiceLevels.Where(l => l.Id != level.Id).ToList();
            _moveTo = Targets.FirstOrDefault();

            DeleteCommand = new RelayCommand(() =>
            {
                OperationResult result = serviceLevels.Delete(airline, level, MoveTo);

                if (!result.Success)
                {
                    Problem = result.Reason;
                    OnPropertyChanged(nameof(Problem));
                    return;
                }

                deleted();
                ModalService.Instance.Close();
            });

            CancelCommand = new RelayCommand(() => ModalService.Instance.Close());
        }
    }
}
