using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// One service level's column: the player's draft of it, and the summary figures of that draft. The
    /// airline's own level is untouched until the page saves.
    /// </summary>
    public class ServiceColumnViewModel : _BaseViewModel
    {
        private const string _nothing = "–";

        private readonly IServiceLevelService _serviceLevels;
        private readonly Airline _airline;
        private readonly Action _changed;

        private string _name;
        private ServiceOption<CabinCrewLevel> _crew;

        /// <summary>The stored level this column drafts.</summary>
        public string Id { get; }

        public ICommand SeeRoutesCommand { get; }
        public ICommand DeleteCommand { get; }

        public string Name
        {
            get => _name;
            set
            {
                if (_name == value)
                    return;

                _name = value;
                OnPropertyChanged(nameof(Name));
                _changed();
            }
        }

        public IReadOnlyList<ServiceOption<CabinCrewLevel>> CrewOptions { get; }

        public ServiceOption<CabinCrewLevel> Crew
        {
            get => _crew;
            set
            {
                // The dropdown reports null while its text is being cleared: that is not a choice
                bool isChoice = value != null && value != _crew;
                if (isChoice)
                    _crew = value;

                OnPropertyChanged(nameof(Crew));

                if (isChoice)
                {
                    UpdateServed();
                    OnSettingChanged();
                }
            }
        }

        /// <summary>One per cabin, highest first, in the order of the page's row labels.</summary>
        public IReadOnlyList<ServiceCateringCellViewModel> Catering { get; }

        // Summary figures of the draft
        public double Appeal { get; private set; }
        public string CrewCostText { get; private set; }
        public string CateringCostText { get; private set; }
        public int RouteCount { get; private set; }

        public ServiceColumnViewModel(IServiceLevelService serviceLevels, Airline airline, ServiceLevel level, Action changed,
            Action<ServiceColumnViewModel> seeRoutes, Action<ServiceColumnViewModel> delete)
        {
            _serviceLevels = serviceLevels;
            _airline = airline;
            _changed = changed;
            Id = level.Id;
            SeeRoutesCommand = new RelayCommand(() => seeRoutes(this));
            DeleteCommand = new RelayCommand(() => delete(this));
            _name = level.Name;

            CrewOptions = Enum.GetValues(typeof(CabinCrewLevel)).Cast<CabinCrewLevel>()
                .Select(c => new ServiceOption<CabinCrewLevel>(c))
                .ToList();
            _crew = CrewOptions.First(o => o.Value == level.Crew);

            Catering = CabinClassInfo.ConfigOrder
                .Select(c => new ServiceCateringCellViewModel(c, level.GetCatering(c),
                    !airline.UnlockedCabinClasses.Contains(c), OnSettingChanged))
                .ToList();
            UpdateServed();

            RefreshRouteCount();

            Calculate();
        }

        /// <summary>Counts the routes again, after a popup has moved some. The draft is left as it is.</summary>
        public void RefreshRouteCount()
        {
            RouteCount = _serviceLevels.GetRoutes(_airline, _airline.GetServiceLevel(Id)).Count;
            OnPropertyChanged(nameof(RouteCount));
        }

        /// <summary>The level as the column shows it now, under the original's id.</summary>
        public ServiceLevel ToServiceLevel()
        {
            return new ServiceLevel(Id, Name, Crew.Value,
                Catering.ToDictionary(c => c.CabinClass, c => c.Selected.Value));
        }

        /// <summary>Whether the draft differs from the stored level.</summary>
        public bool HasChanges
        {
            get
            {
                ServiceLevel stored = _airline.GetServiceLevel(Id);

                return Name != stored.Name || Crew.Value != stored.Crew
                    || Catering.Any(c => c.Selected.Value != stored.GetCatering(c.CabinClass));
            }
        }

        private void UpdateServed()
        {
            foreach (ServiceCateringCellViewModel cell in Catering)
                cell.SetServed(Crew.Value != CabinCrewLevel.None);
        }

        private void OnSettingChanged()
        {
            Calculate();
            OnPropertyChanged(nameof(Appeal));
            OnPropertyChanged(nameof(CrewCostText));
            OnPropertyChanged(nameof(CateringCostText));
            _changed();
        }

        private void Calculate()
        {
            ServiceLevel draft = ToServiceLevel();

            Appeal = _serviceLevels.GetAverageAppeal(_airline, draft);

            Price crew = _serviceLevels.GetCrewCostPerPassengerHour(_airline, draft);
            CrewCostText = crew == null ? _nothing : "≈ " + crew;
            CateringCostText = "≈ " + _serviceLevels.GetCateringCostPerPassenger(_airline, draft);
        }
    }
}
