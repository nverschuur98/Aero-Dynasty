using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management.Popup
{
    /// <summary>A new service level: its name, and which level's settings it starts with.</summary>
    public class NewServiceLevelPopupViewModel : _BaseViewModel
    {
        private ServiceLevel _copyFrom;

        public string Name { get; set; }

        public IReadOnlyList<ServiceLevel> Levels { get; }

        public ServiceLevel CopyFrom
        {
            get => _copyFrom;
            set
            {
                // The dropdown reports null while its text is being cleared: that is not a choice
                if (value != null)
                    _copyFrom = value;

                OnPropertyChanged(nameof(CopyFrom));
            }
        }

        /// <summary>Why Create refused, or null.</summary>
        public string Problem { get; private set; }

        public ICommand CreateCommand { get; }
        public ICommand CancelCommand { get; }

        /// <param name="getSettings">The settings to copy for a chosen level, as the page shows them.</param>
        /// <param name="created">Invoked once the level exists, before the popup closes.</param>
        public NewServiceLevelPopupViewModel(IServiceLevelService serviceLevels, Airline airline,
            Func<ServiceLevel, ServiceLevel> getSettings, Action created)
        {
            Levels = airline.ServiceLevels;
            _copyFrom = Levels.First(l => l.IsStandard);

            CreateCommand = new RelayCommand(() =>
            {
                OperationResult<ServiceLevel> result = serviceLevels.Create(airline, Name, getSettings(CopyFrom));

                if (!result.Success)
                {
                    Problem = result.Reason;
                    OnPropertyChanged(nameof(Problem));
                    return;
                }

                created();
                ModalService.Instance.Close();
            });

            CancelCommand = new RelayCommand(() => ModalService.Instance.Close());
        }
    }
}
