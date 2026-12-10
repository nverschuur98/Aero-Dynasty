using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Settings
{
    /// <summary>
    /// Backs the redesigned New Game screen - a strict linear 5-step wizard (Profile, Mode, Airline,
    /// Hub, Review) hosted by the reusable <c>AeroDynasty.WPF.Views.Page.Wizard</c> control.
    ///
    /// <para>
    /// This pass is UI only. Every field the wizard collects beyond the original two
    /// (<see cref="SelectedAirline"/>, <see cref="SelectedStartingYear"/>) - the player's name, the
    /// game mode, the historical-accuracy toggle, the difficulty preset and sliders, the home hub -
    /// is captured here but NOT passed to Core: <see cref="CreateNewGame"/> still calls the unchanged
    /// <see cref="SaveGameManager.NewGame(Airline, int)"/>. The one new field that visibly does
    /// something is <see cref="HistoricallyAccurate"/>, which clamps the Step 4 hub list to the
    /// chosen airline's home country.
    /// </para>
    /// </summary>
    public class NewGameViewModel : _BaseViewModel
    {
        // Private vars
        private int _currentStep;
        private string _firstName;
        private string _lastName;

        private int _selectedStartingYear;
        private NewGameMode _gameMode;
        private bool _historicallyAccurate;

        private GameDifficulty _difficultyPreset;
        private double _startingCapitalLevel;
        private double _competitorLevel;
        private double _demandStabilityLevel;
        private double _fuelStabilityLevel;
        private bool _applyingPreset; // suppresses the "hand-moved a slider => Custom" flip while a preset is applied

        private Airline _selectedAirline;
        private string _airlineSearchString;

        private ICollectionView _hubAirports;
        private string _hubSearchString;
        private Airport _selectedHub;

        // ---- Step 1: Profile -------------------------------------------------------------------

        public string FirstName
        {
            get => _firstName;
            set { _firstName = value; OnPropertyChanged(nameof(FirstName)); RaiseStepValidity(); }
        }

        public string LastName
        {
            get => _lastName;
            set { _lastName = value; OnPropertyChanged(nameof(LastName)); RaiseStepValidity(); }
        }

        // ---- Step 2: Mode, era, difficulty ---------------------------------------------------

        public List<int> AvailableStartingYears { get; }

        public int SelectedStartingYear
        {
            get => _selectedStartingYear;
            set
            {
                _selectedStartingYear = value;
                OnPropertyChanged(nameof(SelectedStartingYear));
                OnPropertyChanged(nameof(EraCaption));
                RaiseStepValidity();
                RebuildHubAirports(); // the hub list is scoped to airports active in this year
            }
        }

        public NewGameMode GameMode
        {
            get => _gameMode;
            set
            {
                _gameMode = value;
                OnPropertyChanged(nameof(GameMode));
                OnPropertyChanged(nameof(IsFreePlay));
                OnPropertyChanged(nameof(GameModeLabel));
                RaiseStepValidity();
            }
        }

        /// <summary>True while Free Play is selected - gates the accuracy + difficulty block in the view.</summary>
        public bool IsFreePlay => GameMode == NewGameMode.FreePlay;

        /// <summary>Display form of <see cref="GameMode"/> for the review step ("Free Play" / "Campaign").</summary>
        public string GameModeLabel => GameMode == NewGameMode.Campaign ? "Campaign" : "Free Play";

        /// <summary>
        /// UI only for now. When true, Step 4 restricts the hub list to the selected airline's home
        /// country (and, later, the wider historical-accuracy ruleset). Nothing else reads it yet.
        /// </summary>
        public bool HistoricallyAccurate
        {
            get => _historicallyAccurate;
            set
            {
                _historicallyAccurate = value;
                OnPropertyChanged(nameof(HistoricallyAccurate));
                OnPropertyChanged(nameof(HubFilterLabel));
                RebuildHubAirports();
            }
        }

        /// <summary>One-line flavour text for the chosen start year. Static; no Core dependency.</summary>
        public string EraCaption => EraCaptionFor(_selectedStartingYear);

        // Difficulty: real, enabled sliders bound two-way, but inert - nothing consumes these values
        // this pass. The preset buttons drive the four levels; nudging any level by hand drops the
        // selection to Custom.

        public GameDifficulty DifficultyPreset
        {
            get => _difficultyPreset;
            set
            {
                _difficultyPreset = value;
                OnPropertyChanged(nameof(DifficultyPreset));
                OnPropertyChanged(nameof(IsRelaxed));
                OnPropertyChanged(nameof(IsStandard));
                OnPropertyChanged(nameof(IsHard));
                OnPropertyChanged(nameof(IsCustom));
            }
        }

        // Per-preset flags for the difficulty buttons' active-state highlight.
        public bool IsRelaxed => _difficultyPreset == GameDifficulty.Relaxed;
        public bool IsStandard => _difficultyPreset == GameDifficulty.Standard;
        public bool IsHard => _difficultyPreset == GameDifficulty.Hard;
        public bool IsCustom => _difficultyPreset == GameDifficulty.Custom;

        public double StartingCapitalLevel
        {
            get => _startingCapitalLevel;
            set => SetLevel(ref _startingCapitalLevel, value, nameof(StartingCapitalLevel));
        }

        public double CompetitorLevel
        {
            get => _competitorLevel;
            set => SetLevel(ref _competitorLevel, value, nameof(CompetitorLevel));
        }

        public double DemandStabilityLevel
        {
            get => _demandStabilityLevel;
            set => SetLevel(ref _demandStabilityLevel, value, nameof(DemandStabilityLevel));
        }

        public double FuelStabilityLevel
        {
            get => _fuelStabilityLevel;
            set => SetLevel(ref _fuelStabilityLevel, value, nameof(FuelStabilityLevel));
        }

        // ---- Step 3: Airline ---------------------------------------------------------------

        public ObservableCollection<Airline> AvailableAirlines { get; }

        /// <summary>Searchable, name-sorted view of the airlines for the Step 3 list.</summary>
        public ICollectionView AirlinesView { get; }

        public string AirlineSearchString
        {
            get => _airlineSearchString;
            set { _airlineSearchString = value; OnPropertyChanged(nameof(AirlineSearchString)); AirlinesView?.Refresh(); }
        }

        public Airline SelectedAirline
        {
            get => _selectedAirline;
            set
            {
                _selectedAirline = value;
                OnPropertyChanged(nameof(SelectedAirline));
                OnPropertyChanged(nameof(HubFilterLabel));
                RaiseStepValidity();
                SelectedHub = null;    // a different airline means a different hub
                RebuildHubAirports();
            }
        }

        // ---- Step 4: Home hub ------------------------------------------------------------

        public ICollectionView HubAirports
        {
            get => _hubAirports;
            private set { _hubAirports = value; OnPropertyChanged(nameof(HubAirports)); }
        }

        public string HubSearchString
        {
            get => _hubSearchString;
            set { _hubSearchString = value; OnPropertyChanged(nameof(HubSearchString)); HubAirports?.Refresh(); }
        }

        public Airport SelectedHub
        {
            get => _selectedHub;
            set { _selectedHub = value; OnPropertyChanged(nameof(SelectedHub)); RaiseStepValidity(); }
        }

        /// <summary>Caption for the Step 4 filter pill - says whether the hub list is clamped.</summary>
        public string HubFilterLabel
        {
            get
            {
                if (!HistoricallyAccurate)
                    return "All countries";

                return _selectedAirline?.Country != null
                    ? $"{_selectedAirline.Country.Name} only - historically accurate"
                    : "Home country only - historically accurate";
            }
        }

        // ---- Wizard plumbing ----------------------------------------------------------

        public int CurrentStep
        {
            get => _currentStep;
            set { _currentStep = value; OnPropertyChanged(nameof(CurrentStep)); }
        }

        public bool Step1Valid => !string.IsNullOrWhiteSpace(FirstName) && !string.IsNullOrWhiteSpace(LastName);
        public bool Step2Valid => SelectedStartingYear > 0;
        public bool Step3Valid => SelectedAirline != null;
        public bool Step4Valid => SelectedHub != null;
        public bool Step5Valid => Step1Valid && Step2Valid && Step3Valid && Step4Valid;

        // Commands and events
        public ICommand CreateNewGameCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand SelectFreePlayCommand { get; }
        public ICommand ApplyDifficultyPresetCommand { get; }
        public ICommand SelectHubCommand { get; }

        public event Action CloseRequest;

        // Constructor
        public NewGameViewModel()
        {
            AvailableStartingYears = new List<int>();
            for (int y = 1946; y <= DateTime.Now.Year; y++)
                AvailableStartingYears.Add(y);

            AvailableAirlines = GameData.Instance.Airlines;

            // A fresh List gives a private default view, so the search filter set here never touches
            // the shared Airlines view the Airlines screen uses (same approach as EditRouteViewModel).
            AirlinesView = CollectionViewSource.GetDefaultView(GameData.Instance.Airlines.ToList());
            AirlinesView.SortDescriptions.Add(new SortDescription(nameof(Airline.Name), ListSortDirection.Ascending));
            AirlinesView.Filter = AirlineFilter;

            // Starting state matches the mockup: 1946, Free Play, historically accurate on, Standard
            // difficulty. Fields are set directly so the setters' rebuild/notify side effects don't
            // run against half-built state - RebuildHubAirports is called once explicitly below.
            _selectedStartingYear = 1946;
            _gameMode = NewGameMode.FreePlay;
            _historicallyAccurate = true;
            ApplyDifficultyLevels(GameDifficulty.Standard);
            _difficultyPreset = GameDifficulty.Standard;

            RebuildHubAirports();

            CreateNewGameCommand = new RelayCommand(CreateNewGame);
            CancelCommand = new RelayCommand(() => CloseRequest?.Invoke());
            SelectFreePlayCommand = new RelayCommand(() => GameMode = NewGameMode.FreePlay);
            ApplyDifficultyPresetCommand = new RelayCommand<string>(ApplyDifficultyPreset);
            SelectHubCommand = new RelayCommand<Airport>(airport => { if (airport != null) SelectedHub = airport; });
        }

        // Private funcs

        /// <summary>Re-raises every per-step validity flag - cheap, and keeps the wizard's Next/Finish gating in sync.</summary>
        private void RaiseStepValidity()
        {
            OnPropertyChanged(nameof(Step1Valid));
            OnPropertyChanged(nameof(Step2Valid));
            OnPropertyChanged(nameof(Step3Valid));
            OnPropertyChanged(nameof(Step4Valid));
            OnPropertyChanged(nameof(Step5Valid));
        }

        private void SetLevel(ref double field, double value, string propertyName)
        {
            if (field == value)
                return;

            field = value;
            OnPropertyChanged(propertyName);

            if (!_applyingPreset)
                DifficultyPreset = GameDifficulty.Custom;
        }

        private bool AirlineFilter(object item)
        {
            if (!(item is Airline airline))
                return false;

            if (string.IsNullOrWhiteSpace(_airlineSearchString))
                return true;

            string term = _airlineSearchString.Trim();
            return (airline.Name?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                || (airline.Country?.Name?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// Rebuilds <see cref="HubAirports"/> from the airports whose active period contains 1 Jan of
        /// the selected start year, optionally clamped to the selected airline's country when
        /// <see cref="HistoricallyAccurate"/> is on. The search term is layered on as a live
        /// <see cref="ICollectionView.Filter"/>.
        ///
        /// Uses the period (<c>StartDate</c>/<c>EndDate</c>) directly rather than
        /// <c>Airport.IsActive</c>, because during new-game setup the game clock isn't at the start
        /// year yet, so <c>IsActive</c> would reflect whatever date the previous session left behind.
        /// Same rebuild-the-view shape as EditRouteViewModel's country filter.
        ///
        /// The home-country clamp has the same date problem and gets the same cure.
        /// <c>Airport.Country</c> is the live <c>AreaCountryMap</c> - the game clock's world - which
        /// before a game starts is just the load-time placeholder (every area parked on one arbitrary
        /// country), so comparing it to the airline's country matched nothing and Step 4 listed zero
        /// airports (known_bugs #40). The clamp instead asks Core which areas belonged to the airline's
        /// nation on the start date (<see cref="AreaChangeManager.GetAreasOfNationOn"/>).
        /// </summary>
        private void RebuildHubAirports()
        {
            int year = _selectedStartingYear > 0 ? _selectedStartingYear : 1946;
            DateTime start = new DateTime(year, 1, 1);

            IEnumerable<Airport> source = GameData.Instance.Airports
                .Where(a => start >= a.StartDate && start < a.EndDate);

            if (_historicallyAccurate && _selectedAirline?.Country != null)
            {
                HashSet<Area> homeAreas = AreaChangeManager.GetAreasOfNationOn(_selectedAirline.Country, start);
                source = source.Where(a => homeAreas.Contains(a.Area));
            }

            List<Airport> eligible = source.ToList();

            ICollectionView view = CollectionViewSource.GetDefaultView(eligible);
            view.SortDescriptions.Add(new SortDescription(nameof(Airport.Name), ListSortDirection.Ascending));
            view.Filter = HubFilter;

            HubAirports = view;

            // Drop a hub the rebuilt list no longer contains (e.g. after turning on historical
            // accuracy for an airline based in another country). Checked against the eligible set,
            // not the view, so an active search term can't spuriously clear a still-valid hub.
            if (_selectedHub != null && !eligible.Contains(_selectedHub))
                SelectedHub = null;
        }

        private bool HubFilter(object item)
        {
            if (!(item is Airport airport))
                return false;

            if (string.IsNullOrWhiteSpace(_hubSearchString))
                return true;

            string term = _hubSearchString.Trim();
            return (airport.Name?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                || (airport.ICAO?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                || (airport.IATA?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                || (airport.Town?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void ApplyDifficultyPreset(string preset)
        {
            if (!Enum.TryParse(preset, true, out GameDifficulty parsed))
                return;

            if (parsed != GameDifficulty.Custom)
                ApplyDifficultyLevels(parsed);

            DifficultyPreset = parsed;
        }

        private void ApplyDifficultyLevels(GameDifficulty preset)
        {
            _applyingPreset = true;
            try
            {
                switch (preset)
                {
                    case GameDifficulty.Relaxed:
                        StartingCapitalLevel = 0.75;
                        CompetitorLevel = 0.30;
                        DemandStabilityLevel = 0.75;
                        FuelStabilityLevel = 0.75;
                        break;
                    case GameDifficulty.Hard:
                        StartingCapitalLevel = 0.30;
                        CompetitorLevel = 0.75;
                        DemandStabilityLevel = 0.30;
                        FuelStabilityLevel = 0.30;
                        break;
                    default: // Standard
                        StartingCapitalLevel = 0.50;
                        CompetitorLevel = 0.50;
                        DemandStabilityLevel = 0.50;
                        FuelStabilityLevel = 0.50;
                        break;
                }
            }
            finally
            {
                _applyingPreset = false;
            }
        }

        private static string EraCaptionFor(int year)
        {
            if (year <= 0) return string.Empty;
            if (year < 1950) return "The dawn of civil aviation - propliners rule; the jet age is a decade away.";
            if (year < 1960) return "The propliner's golden afternoon - pressurised airliners open up the world.";
            if (year < 1970) return "The jet age arrives - the 707 and DC-8 shrink the planet.";
            if (year < 1980) return "Widebodies and the 747 - mass air travel takes off.";
            if (year < 1990) return "Deregulation and hub-and-spoke remake the route map.";
            if (year < 2000) return "Global alliances form; the twinjet crosses every ocean.";
            if (year < 2010) return "Low-cost carriers surge; the A380 and 787 define a new generation.";
            if (year < 2020) return "Ultra-long-haul and the re-engined narrowbody era.";
            return "A network reshaped by disruption, recovery and the push to decarbonise.";
        }

        // Command and event handling

        private void CreateNewGame()
        {
            if (!Step5Valid)
                return;

            // Unchanged from before the redesign: name, hub, mode and difficulty are collected by the
            // wizard but not yet threaded into Core.
            SaveGameManager.NewGame(SelectedAirline, SelectedStartingYear);
            CloseRequest?.Invoke();
        }
    }

    /// <summary>New-game mode. Campaign is a disabled placeholder in the view for now.</summary>
    public enum NewGameMode
    {
        FreePlay,
        Campaign
    }

    /// <summary>Difficulty preset for Step 2. Nudging any slider by hand switches this to <see cref="Custom"/>.</summary>
    public enum GameDifficulty
    {
        Relaxed,
        Standard,
        Hard,
        Custom
    }
}
