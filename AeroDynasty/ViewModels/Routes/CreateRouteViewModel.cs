using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Routes.Popup;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Shared;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;

namespace AeroDynasty.ViewModels.Routes
{
    /// <summary>
    /// Creating a new route (replaces EditRouteViewModel, whose four cascading dropdowns, $0 default
    /// price and missing duplicate check were known bugs #47/#48). One page, no steps: pick the From
    /// airport, then see the destinations ranked by how many passengers want to go there (with distance,
    /// rivals and which of your airliners can fly it), pick one, check the preview, set the starting
    /// prices (all researched cabins, preset to the market rate), and create - optionally straight into
    /// the planner.
    ///
    /// The preview is a throwaway <see cref="Route"/> that is never added to GameData.Routes: it is only
    /// there so the market rate, the demand multiplier and the runway/range check come from the same code
    /// the real route will use, instead of a second copy of that maths.
    /// </summary>
    public class CreateRouteViewModel : _BaseViewModel
    {
        // At most this many destinations are listed (the best by demand), plus the selected one. The list
        // does not scroll on its own (the page does), so this also keeps the page a sane length.
        private const int _maxDestinations = 25;

        // Private vars
        private readonly IRouteService _routeService = new RouteService();
        private Airport _selectedOrigin;
        private Airport _selectedDestination;
        private bool _onlyInRange = true;
        private bool _hideServed = true;
        private Dictionary<Airport, double> _demandFromOrigin = new Dictionary<Airport, double>();
        private Dictionary<Airport, int> _rivalsFromOrigin = new Dictionary<Airport, int>();
        private Route _previewRoute;
        private AirportCardViewModel _originCard = new AirportCardViewModel(null);
        private AirportCardViewModel _destinationCard = new AirportCardViewModel(null);
        private ICollectionView _mapAirports;
        private IReadOnlyList<RouteAirlinerFit> _airlinerFits = new List<RouteAirlinerFit>();
        private IReadOnlyList<RouteRivalRow> _rivals = new List<RouteRivalRow>();
        private IReadOnlyList<CabinPriceRowViewModel> _cabins = new List<CabinPriceRowViewModel>();
        private string _servedNotice, _fleetNotice, _runwayNotice, _demandNote, _createProblem;

        private readonly Airline _owner = GameData.Instance.UserData.Airline;

        // Public vars - airport pickers (two views, so the two ComboInputs never share filter state)
        public ICollectionView OriginAirports { get; } = Airport.GetAirports();
        public ICollectionView DestinationAirports { get; } = Airport.GetAirports();

        public Airport SelectedOrigin
        {
            get => _selectedOrigin;
            set
            {
                if (_selectedOrigin == value)
                    return;

                _selectedOrigin = value;
                OnPropertyChanged(nameof(SelectedOrigin));
                OriginCard = new AirportCardViewModel(value);

                // The old destination may now be the origin or no longer make sense: start the choice again.
                _selectedDestination = value != null && _selectedDestination == value ? null : _selectedDestination;
                OnPropertyChanged(nameof(SelectedDestination));
                DestinationCard = new AirportCardViewModel(_selectedDestination);

                RebuildForOrigin();
            }
        }

        public Airport SelectedDestination
        {
            get => _selectedDestination;
            set
            {
                if (_selectedDestination == value)
                    return;

                _selectedDestination = value;
                OnPropertyChanged(nameof(SelectedDestination));
                DestinationCard = new AirportCardViewModel(value);

                foreach (DestinationRowViewModel row in Destinations)
                    row.IsSelected = row.Airport == value;

                RebuildPreview();
            }
        }

        public AirportCardViewModel OriginCard { get => _originCard; private set { _originCard = value; OnPropertyChanged(nameof(OriginCard)); } }
        public AirportCardViewModel DestinationCard { get => _destinationCard; private set { _destinationCard = value; OnPropertyChanged(nameof(DestinationCard)); } }

        /// <summary>Airports the player already flies from or to, most routes first - quick picks for the From card.</summary>
        public IReadOnlyList<AirportChipRow> FlownAirports { get; private set; } = new List<AirportChipRow>();

        // Public vars - the ranking
        public ObservableCollection<DestinationRowViewModel> Destinations { get; } = new ObservableCollection<DestinationRowViewModel>();
        public bool HasDestinations => Destinations.Count > 0;
        public bool HasOrigin => _selectedOrigin != null;
        public string RankingTitle => _selectedOrigin == null
            ? "Where to? Choose a From airport first"
            : $"Where to? Ranked by weekly demand from {_selectedOrigin.ICAO}";

        public bool OnlyInRange
        {
            get => _onlyInRange;
            private set { _onlyInRange = value; OnPropertyChanged(nameof(OnlyInRange)); }
        }

        public bool HideServed
        {
            get => _hideServed;
            private set { _hideServed = value; OnPropertyChanged(nameof(HideServed)); }
        }

        // Public vars - map
        public ICollectionView MapAirports { get => _mapAirports; private set { _mapAirports = value; OnPropertyChanged(nameof(MapAirports)); } }
        public Route PreviewRoute { get => _previewRoute; private set { _previewRoute = value; OnPropertyChanged(nameof(PreviewRoute)); OnPropertyChanged(nameof(HasPreview)); } }
        public bool HasPreview => _previewRoute != null;

        // Public vars - preview
        public string PreviewTitle => _previewRoute == null ? null : $"{_previewRoute.Origin.ICAO} > {_previewRoute.Destination.ICAO}";
        public string PreviewDistanceText => _previewRoute == null ? null : $"{_previewRoute.Distance:N0} km";
        public IReadOnlyList<RouteAirlinerFit> AirlinerFits { get => _airlinerFits; private set { _airlinerFits = value; OnPropertyChanged(nameof(AirlinerFits)); } }
        public IReadOnlyList<RouteRivalRow> Rivals { get => _rivals; private set { _rivals = value; OnPropertyChanged(nameof(Rivals)); OnPropertyChanged(nameof(HasRivals)); } }
        public bool HasRivals => _rivals.Count > 0;
        public IReadOnlyList<CabinPriceRowViewModel> Cabins { get => _cabins; private set { _cabins = value; OnPropertyChanged(nameof(Cabins)); } }
        public string DemandNote { get => _demandNote; private set { _demandNote = value; OnPropertyChanged(nameof(DemandNote)); } }

        /// <summary>Why pressing Create was refused (a fare that cannot be sold); null until it is.</summary>
        public string CreateProblem { get => _createProblem; private set { _createProblem = value; OnPropertyChanged(nameof(CreateProblem)); } }

        /// <summary>Blocks creating: the player already flies this pair (either direction).</summary>
        public string ServedNotice { get => _servedNotice; private set { _servedNotice = value; OnPropertyChanged(nameof(ServedNotice)); OnPropertyChanged(nameof(CanCreate)); } }
        public string FleetNotice { get => _fleetNotice; private set { _fleetNotice = value; OnPropertyChanged(nameof(FleetNotice)); } }
        public string RunwayNotice { get => _runwayNotice; private set { _runwayNotice = value; OnPropertyChanged(nameof(RunwayNotice)); } }

        public bool CanCreate => _previewRoute != null && string.IsNullOrEmpty(_servedNotice);

        // Commands and events
        public ICommand SelectOriginCommand { get; }
        public ICommand SelectDestinationCommand { get; }
        public ICommand MapClickCommand { get; }
        public ICommand ToggleInRangeCommand { get; }
        public ICommand ToggleHideServedCommand { get; }
        public ICommand CreateCommand { get; }
        public ICommand CreateAndPlanCommand { get; }
        public ICommand CancelCommand { get; }

        /// <summary>The new route (already added to GameData.Routes) and whether to go straight on to planning round trips.</summary>
        public event Action<Route, bool> RouteCreated;
        public event Action CloseRequest;

        // Constructor
        public CreateRouteViewModel()
        {
            SelectOriginCommand = new RelayCommand(p => SelectedOrigin = (p as AirportChipRow)?.Airport ?? p as Airport);
            SelectDestinationCommand = new RelayCommand(p => SelectedDestination = (p as DestinationRowViewModel)?.Airport ?? p as Airport);
            MapClickCommand = new RelayCommand(MapClick);
            ToggleInRangeCommand = new RelayCommand(() => { OnlyInRange = !OnlyInRange; RebuildDestinations(); });
            ToggleHideServedCommand = new RelayCommand(() => { HideServed = !HideServed; RebuildDestinations(); });
            CreateCommand = new RelayCommand(() => Create(false));
            CreateAndPlanCommand = new RelayCommand(() => Create(true));
            CancelCommand = new RelayCommand(() => CloseRequest?.Invoke());

            BuildFlownAirports();
            RebuildMap();
        }

        // Private funcs

        /// <summary>Airports at either end of the player's routes, ordered by how many routes touch them.</summary>
        private void BuildFlownAirports()
        {
            FlownAirports = GameData.Instance.Routes
                .Where(r => r.Owner == _owner)
                .SelectMany(r => new[] { r.Origin, r.Destination })
                .GroupBy(a => a)
                .OrderByDescending(g => g.Count())
                .Take(6)
                .Select(g => new AirportChipRow { Airport = g.Key, Label = $"{g.Key.ICAO} - {g.Count()} route{(g.Count() == 1 ? string.Empty : "s")}" })
                .ToList();

            OnPropertyChanged(nameof(FlownAirports));
        }

        private List<Airliner> OwnedAirliners()
        {
            return GameData.Instance.Airliners.Where(a => a.Owner == _owner).ToList();
        }

        /// <summary>Everything that depends on which airport we fly from: the demand table for it, the ranking, the map.</summary>
        private void RebuildForOrigin()
        {
            _demandFromOrigin = _selectedOrigin == null
                ? new Dictionary<Airport, double>()
                : RouteMarketAnalysis.GetWeeklyDemandFrom(_selectedOrigin);

            _rivalsFromOrigin = _selectedOrigin == null
                ? new Dictionary<Airport, int>()
                : RouteMarketAnalysis.GetRivalCountsFrom(_selectedOrigin, _owner);

            OnPropertyChanged(nameof(HasOrigin));
            OnPropertyChanged(nameof(RankingTitle));

            RebuildDestinations();
            RebuildPreview();
        }

        private void RebuildDestinations()
        {
            Destinations.Clear();

            if (_selectedOrigin != null)
            {
                List<Airliner> owned = OwnedAirliners();
                // The fit depends on the model alone, so each model is judged once per destination.
                var ownedModels = owned.GroupBy(a => a.Model).Select(g => new { Model = g.Key, Count = g.Count() }).ToList();
                HashSet<Airport> served = new HashSet<Airport>(GameData.Instance.Routes
                    .Where(r => r.Owner == _owner && (r.Origin == _selectedOrigin || r.Destination == _selectedOrigin))
                    .Select(r => r.Origin == _selectedOrigin ? r.Destination : r.Origin));

                double biggest = _demandFromOrigin.Count == 0 ? 0 : _demandFromOrigin.Values.Max();
                System.Windows.Media.Brush bar = ThemeBrushes.Get("SecondaryBrush");
                System.Windows.Media.Brush track = ThemeBrushes.Get("ControlBorderBrush");

                foreach (KeyValuePair<Airport, double> candidate in _demandFromOrigin.OrderByDescending(kv => kv.Value))
                {
                    Airport airport = candidate.Key;

                    if (airport == _selectedOrigin || !airport.IsActive)
                        continue;

                    bool isSelected = airport == _selectedDestination;
                    bool isServed = served.Contains(airport);

                    if (_hideServed && isServed && !isSelected)
                        continue;

                    double km = GeoUtilities.CalculateDistance(_selectedOrigin.Coordinates, airport.Coordinates);
                    int fitting = ownedModels
                        .Where(m => Route.GetAirlinerProblem(_selectedOrigin, airport, m.Model) == null)
                        .Sum(m => m.Count);

                    if (_onlyInRange && owned.Count > 0 && fitting == 0 && !isSelected)
                        continue;

                    _rivalsFromOrigin.TryGetValue(airport, out int rivals);

                    Destinations.Add(new DestinationRowViewModel(airport, km, candidate.Value, biggest, rivals, fitting, owned.Count, isServed, bar, track)
                    {
                        IsSelected = isSelected
                    });

                    if (Destinations.Count >= _maxDestinations)
                        break;
                }
            }

            OnPropertyChanged(nameof(HasDestinations));
            RebuildMap();
        }

        /// <summary>Which airports the map shows: the origin and the listed destinations, or - before an origin is chosen - where the player already flies.</summary>
        private void RebuildMap()
        {
            List<Airport> airports = new List<Airport>();

            if (_selectedOrigin == null)
            {
                airports.AddRange(FlownAirports.Select(f => f.Airport));
            }
            else
            {
                airports.Add(_selectedOrigin);
                airports.AddRange(Destinations.Select(d => d.Airport));
            }

            MapAirports = CollectionViewSource.GetDefaultView(airports);
        }

        private void MapClick(object parameter)
        {
            if (!(parameter is Airport airport))
                return;

            if (_selectedOrigin == null)
                SelectedOrigin = airport;
            else if (airport != _selectedOrigin)
                SelectedDestination = airport;
        }

        /// <summary>Everything that depends on having both airports: the throwaway route, fits, rivals, the price cards, the notices.</summary>
        private void RebuildPreview()
        {
            CreateProblem = null;

            if (_selectedOrigin == null || _selectedDestination == null || _selectedOrigin == _selectedDestination)
            {
                PreviewRoute = null;
                AirlinerFits = new List<RouteAirlinerFit>();
                Rivals = new List<RouteRivalRow>();
                Cabins = new List<CabinPriceRowViewModel>();
                ServedNotice = FleetNotice = RunwayNotice = DemandNote = null;
                RaisePreviewText();
                return;
            }

            // The throwaway route: priced at the market rate in every researched cabin, all of them switched on.
            Route preview = new Route(_selectedOrigin, _selectedDestination, _owner, new Price(0));

            foreach (CabinClass cabin in CabinClassInfo.AllClasses.Where(c => _owner.UnlockedCabinClasses.Contains(c)))
            {
                preview.SetTicketPrice(cabin, preview.GetTargetTicketPrice(cabin));
                preview.SetClassEnabled(cabin, true);
            }

            PreviewRoute = preview;
            RaisePreviewText();

            // Your airliners
            List<Airliner> owned = OwnedAirliners();
            AirlinerFits = owned.Select(a =>
            {
                string problem = preview.GetAirlinerProblem(a);

                return new RouteAirlinerFit
                {
                    Registration = a.Registration.ReturnValue,
                    ModelName = a.Model.Name,
                    IsOk = problem == null,
                    Problem = problem,
                    ResultText = problem == null
                        ? ScheduleFormatting.Duration(RouteSchedule.GetFlightDuration(preview.Origin, preview.Destination, a)) + " each way"
                        : (a.Model.maxRange < preview.Distance ? $"range {a.Model.maxRange:N0} km: too short" : "runway too short")
                };
            }).ToList();

            FleetNotice = owned.Count == 0
                ? "You have no airliners yet. You can create the route now and add airliners to it later."
                : (AirlinerFits.Any(f => f.IsOk) ? null : "None of your airliners can fly this route.");

            // Rivals
            Rivals = RouteMarketAnalysis.GetCompetitorRoutes(preview)
                .GroupBy(r => r.Owner)
                .Select(g => new RouteRivalRow
                {
                    Name = g.Key.Name,
                    Detail = $"{g.Sum(r => r.ScheduledFlights.Count)} round trips / week, Economy {g.First().GetTicketPrice(CabinClass.Economy)}"
                })
                .ToList();

            // Demand, per researched cabin, and the price cards (they read the throwaway route)
            _demandFromOrigin.TryGetValue(_selectedDestination, out double weeklyDemand);

            Cabins = CabinClassInfo.AllClasses
                .Where(c => _owner.UnlockedCabinClasses.Contains(c))
                .Select(c => new CabinPriceRowViewModel(preview, c,
                    $"{RouteMarketAnalysis.GetWeeklyBaseDemand(weeklyDemand, c):N0} passengers wanting to go / week"))
                .ToList();

            DemandNote = weeklyDemand <= 0 ? "No passenger demand is recorded between these airports." : null;

            // Runways, and the block on a pair you already fly
            RunwayNotice = $"Longest runways: {_selectedOrigin.ICAO} {_selectedOrigin.LongestRunwayLength:N0} m, {_selectedDestination.ICAO} {_selectedDestination.LongestRunwayLength:N0} m.";

            ServedNotice = _routeService.CheckCreate(_owner, _selectedOrigin, _selectedDestination);
        }

        private void RaisePreviewText()
        {
            OnPropertyChanged(nameof(PreviewTitle));
            OnPropertyChanged(nameof(PreviewDistanceText));
            OnPropertyChanged(nameof(CanCreate));
        }

        // Command handling
        private void Create(bool planRoundTrips)
        {
            if (!CanCreate)
                return;

            OperationResult<Route> result = _routeService.Create(_owner, _selectedOrigin, _selectedDestination,
                Cabins.Select(row => new CabinFare(row.CabinClass, new Price(row.Price), row.IsEnabled)).ToList());

            if (!result.Success)
            {
                CreateProblem = result.Reason;
                return;
            }

            RouteCreated?.Invoke(result.Value, planRoundTrips);
        }
    }
}
