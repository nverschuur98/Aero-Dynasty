using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Form;
using AeroDynasty.WPF.Views.Shared;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;

namespace AeroDynasty.ViewModels.Routes.Popup
{
    /// <summary>
    /// The route planner popup (replaces RouteScheduleViewModel, which let the player add one flight at a
    /// time from four dropdowns). Top to bottom the player: sees the route, picks (or adds) an airliner,
    /// sees what a round trip with it looks like, ticks the days and a departure time, checks the week
    /// preview and the seats-versus-demand footer, then adds. The return flight is placed automatically
    /// (30 minute turnaround). Everything a round trip needs to be judged - time, seats, competitors,
    /// demand - is computed here from Core; the view only binds.
    ///
    /// One RouteSchedule is one round trip, so "round trips" is the unit used everywhere on screen.
    /// Rejections from Core (airliner already flying, runway, range) are shown, never swallowed (known bug #45).
    /// </summary>
    public class RoutePlannerViewModel : _BaseViewModel
    {
        // Private vars
        private const int SuggestionCount = 4;
        private static readonly TimeSpan _defaultDeparture = TimeSpan.FromHours(8);

        private readonly IRouteService _routeService = new RouteService();
        private readonly Route _route;
        private readonly double _weeklyDemandTotal;

        private bool _refreshing;
        private PlannerAirlinerRow _selectedRow;
        private int _daysMask = DayPicker.Weekdays;
        private TimeSpan _departureTime = _defaultDeparture;
        private bool _isAddingAirliner;
        private Airliner _airlinerToAdd;
        private PlannerAirlinerRow _removalCandidate;

        private string _rotationText;
        private IReadOnlyList<BarSegment> _rotationSegments;
        private string _cruiseText;
        private string _rangeText;
        private bool _rangeIsOk = true;
        private string _turnaroundText;
        private string _maxPerDayText;
        private IReadOnlyList<PlannerCabinTile> _cabinTiles = new List<PlannerCabinTile>();

        private IReadOnlyList<PlannerSuggestion> _suggestions = new List<PlannerSuggestion>();
        private string _legOutText;
        private string _turnText;
        private string _legBackText;
        private string _readyText;
        private IReadOnlyList<TimetableItem> _previewItems = new List<TimetableItem>();
        private IReadOnlyList<PlannerPattern> _patterns = new List<PlannerPattern>();

        private IReadOnlyList<PlannerMarketRow> _marketRows = new List<PlannerMarketRow>();
        private IReadOnlyList<PlannerImpactRow> _impactRows = new List<PlannerImpactRow>();
        private string _supplyNoticeText;
        private NoticeSeverity _supplyNoticeSeverity = NoticeSeverity.Info;

        private bool _canAdd;
        private string _addLabel = "Add round trips";
        private string _checkText;

        // Public vars - the route
        public Route Route => _route;
        public string RouteCodes => _route.Origin.ICAO + " > " + _route.Destination.ICAO;
        public string RouteNames => _route.Origin.Name + " to " + _route.Destination.Name;
        public string DistanceText => $"{_route.Distance:N0} km";

        // Public vars - airliners
        public ObservableCollection<PlannerAirlinerRow> Airliners { get; } = new ObservableCollection<PlannerAirlinerRow>();
        public bool HasAirliners => Airliners.Count > 0;

        public PlannerAirlinerRow SelectedRow => _selectedRow;
        public bool HasSelection => _selectedRow != null;
        public string SelectedTitle => _selectedRow == null ? null : _selectedRow.Registration + "   " + _selectedRow.ModelName;
        public string SelectedConfigText => _selectedRow?.ConfigText;

        /// <summary>Airliners the owner could add to this route (range and runways allow it, not already on it).</summary>
        public IReadOnlyList<Airliner> EligibleAirliners =>
            GameData.Instance.Airliners
                .Where(a => a.Owner == _route.Owner && _route.GetAirlinerProblem(a) == null && !_route.AssignedAirliners.Contains(a))
                .ToList();

        public bool HasEligibleAirliners => EligibleAirliners.Count > 0;

        public bool IsAddingAirliner
        {
            get => _isAddingAirliner;
            private set
            {
                _isAddingAirliner = value;
                OnPropertyChanged(nameof(IsAddingAirliner));
            }
        }

        public Airliner AirlinerToAdd
        {
            get => _airlinerToAdd;
            set
            {
                _airlinerToAdd = value;
                OnPropertyChanged(nameof(AirlinerToAdd));
                OnPropertyChanged(nameof(CanConfirmAddAirliner));
            }
        }

        public bool CanConfirmAddAirliner => AirlinerToAdd != null;

        /// <summary>The airliner the player asked to remove, waiting for a yes/no (shown as an inline strip).</summary>
        public PlannerAirlinerRow RemovalCandidate
        {
            get => _removalCandidate;
            private set
            {
                _removalCandidate = value;
                OnPropertyChanged(nameof(RemovalCandidate));
                OnPropertyChanged(nameof(RemovalText));
            }
        }

        public string RemovalText => _removalCandidate == null
            ? null
            : $"Remove {_removalCandidate.Registration} from this route? Its round trips on {_route.Name} will also be removed.";

        // Public vars - the selected airliner's details
        public string RotationText { get => _rotationText; private set { _rotationText = value; OnPropertyChanged(nameof(RotationText)); } }
        public IReadOnlyList<BarSegment> RotationSegments { get => _rotationSegments; private set { _rotationSegments = value; OnPropertyChanged(nameof(RotationSegments)); } }
        public string CruiseText { get => _cruiseText; private set { _cruiseText = value; OnPropertyChanged(nameof(CruiseText)); } }
        public string RangeText { get => _rangeText; private set { _rangeText = value; OnPropertyChanged(nameof(RangeText)); } }
        public bool RangeIsOk { get => _rangeIsOk; private set { _rangeIsOk = value; OnPropertyChanged(nameof(RangeIsOk)); } }
        public string TurnaroundText { get => _turnaroundText; private set { _turnaroundText = value; OnPropertyChanged(nameof(TurnaroundText)); } }
        public string MaxPerDayText { get => _maxPerDayText; private set { _maxPerDayText = value; OnPropertyChanged(nameof(MaxPerDayText)); } }
        public IReadOnlyList<PlannerCabinTile> CabinTiles { get => _cabinTiles; private set { _cabinTiles = value; OnPropertyChanged(nameof(CabinTiles)); } }

        // Public vars - the schedule being built
        /// <summary>Selected weekdays as a DayPicker bitmask (Monday = bit 0).</summary>
        public int DaysMask
        {
            get => _daysMask;
            set
            {
                if (_daysMask == value)
                    return;

                _daysMask = value;
                OnPropertyChanged(nameof(DaysMask));
                RefreshSchedule();
            }
        }

        public TimeSpan DepartureTime
        {
            get => _departureTime;
            set
            {
                if (_departureTime == value)
                    return;

                _departureTime = value;
                OnPropertyChanged(nameof(DepartureTime));

                if (!_refreshing)
                    RefreshSchedule();
            }
        }

        public IReadOnlyList<PlannerSuggestion> Suggestions { get => _suggestions; private set { _suggestions = value; OnPropertyChanged(nameof(Suggestions)); } }
        public string LegOutText { get => _legOutText; private set { _legOutText = value; OnPropertyChanged(nameof(LegOutText)); } }
        public string TurnText { get => _turnText; private set { _turnText = value; OnPropertyChanged(nameof(TurnText)); } }
        public string LegBackText { get => _legBackText; private set { _legBackText = value; OnPropertyChanged(nameof(LegBackText)); } }
        public string ReadyText { get => _readyText; private set { _readyText = value; OnPropertyChanged(nameof(ReadyText)); } }
        public IReadOnlyList<TimetableItem> PreviewItems { get => _previewItems; private set { _previewItems = value; OnPropertyChanged(nameof(PreviewItems)); } }
        public IReadOnlyList<PlannerPattern> Patterns { get => _patterns; private set { _patterns = value; OnPropertyChanged(nameof(Patterns)); OnPropertyChanged(nameof(HasPatterns)); } }
        public bool HasPatterns => _patterns != null && _patterns.Count > 0;

        // Public vars - seats and demand
        public IReadOnlyList<PlannerMarketRow> MarketRows { get => _marketRows; private set { _marketRows = value; OnPropertyChanged(nameof(MarketRows)); } }
        public IReadOnlyList<PlannerImpactRow> ImpactRows { get => _impactRows; private set { _impactRows = value; OnPropertyChanged(nameof(ImpactRows)); } }
        public string SupplyNoticeText { get => _supplyNoticeText; private set { _supplyNoticeText = value; OnPropertyChanged(nameof(SupplyNoticeText)); } }
        public NoticeSeverity SupplyNoticeSeverity { get => _supplyNoticeSeverity; private set { _supplyNoticeSeverity = value; OnPropertyChanged(nameof(SupplyNoticeSeverity)); } }

        // Public vars - adding
        public bool CanAdd { get => _canAdd; private set { _canAdd = value; OnPropertyChanged(nameof(CanAdd)); } }
        public string AddLabel { get => _addLabel; private set { _addLabel = value; OnPropertyChanged(nameof(AddLabel)); } }

        /// <summary>Why the current selection can't be added (airliner busy, runway too short, out of range), or null when it can.</summary>
        public string CheckText { get => _checkText; private set { _checkText = value; OnPropertyChanged(nameof(CheckText)); } }

        // Commands and events
        public ICommand SelectAirlinerCommand { get; }
        public ICommand ToggleAddAirlinerCommand { get; }
        public ICommand ConfirmAddAirlinerCommand { get; }
        public ICommand RequestRemoveAirlinerCommand { get; }
        public ICommand ConfirmRemoveAirlinerCommand { get; }
        public ICommand CancelRemoveAirlinerCommand { get; }
        public ICommand SelectSuggestionCommand { get; }
        public ICommand AddCommand { get; }
        public ICommand RemovePatternCommand { get; }
        public ICommand CloseCommand { get; }
        public event Action CloseRequest;

        // Constructor
        public RoutePlannerViewModel(Route route, Airliner preselectedAirliner = null)
        {
            _route = route;
            _weeklyDemandTotal = RouteMarketAnalysis.GetWeeklyTotalDemand(route);

            SelectAirlinerCommand = new RelayCommand(p => SelectRow(p as PlannerAirlinerRow));
            ToggleAddAirlinerCommand = new RelayCommand(ToggleAddAirliner);
            ConfirmAddAirlinerCommand = new RelayCommand(ConfirmAddAirliner);
            RequestRemoveAirlinerCommand = new RelayCommand(p => RemovalCandidate = p as PlannerAirlinerRow);
            ConfirmRemoveAirlinerCommand = new RelayCommand(ConfirmRemoveAirliner);
            CancelRemoveAirlinerCommand = new RelayCommand(() => RemovalCandidate = null);
            SelectSuggestionCommand = new RelayCommand(p =>
            {
                if (p is PlannerSuggestion suggestion)
                    DepartureTime = suggestion.Time;
            });
            AddCommand = new RelayCommand(Add);
            RemovePatternCommand = new RelayCommand(RemovePattern);
            CloseCommand = new RelayCommand(() => CloseRequest?.Invoke());

            RebuildAirliners();
            SelectRow(Airliners.FirstOrDefault(r => r.Airliner == preselectedAirliner) ?? Airliners.FirstOrDefault());
        }

        // Private funcs - airliner list

        private IReadOnlyList<DayOfWeek> SelectedDays => DayPicker.DaysFromMask(_daysMask).ToList();

        private void RebuildAirliners()
        {
            const double minutesPerWeek = 7 * 24 * 60;
            Airliner selected = _selectedRow?.Airliner;

            Airliners.Clear();

            foreach (Airliner airliner in _route.AssignedAirliners)
            {
                IReadOnlyList<RouteSchedule> everywhere = _route.GetAirlinerSchedules(airliner);
                int onThisRoute = _route.ScheduledFlights.Count(s => s.AssignedAirliner == airliner);
                int busyPercent = (int)Math.Round(everywhere.Sum(s => s.OccupiedDuration.TotalMinutes) / minutesPerWeek * 100);

                string usage = onThisRoute == 0 ? "No round trips yet" : $"{onThisRoute} round trips / wk";
                if (everywhere.Count > 0)
                    usage += $" - {busyPercent}% busy";

                Airliners.Add(new PlannerAirlinerRow(airliner, usage) { IsSelected = airliner == selected });
            }

            OnPropertyChanged(nameof(HasAirliners));
            OnPropertyChanged(nameof(EligibleAirliners));
            OnPropertyChanged(nameof(HasEligibleAirliners));
        }

        private void SelectRow(PlannerAirlinerRow row)
        {
            if (row == null && Airliners.Count > 0)
                return;

            _refreshing = true;

            foreach (PlannerAirlinerRow other in Airliners)
                other.IsSelected = other == row;

            _selectedRow = row;
            OnPropertyChanged(nameof(SelectedRow));
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(SelectedTitle));
            OnPropertyChanged(nameof(SelectedConfigText));

            RefreshDetails();
            RefreshPatterns();

            // Start from the first time this airliner is actually free on the chosen days.
            IReadOnlyList<TimeSpan> free = row == null
                ? new List<TimeSpan>()
                : _route.GetFreeDepartureSlots(row.Airliner, SelectedDays, 1, TimeSpan.Zero);

            _departureTime = free.Count > 0 ? free[0] : _defaultDeparture;
            OnPropertyChanged(nameof(DepartureTime));

            _refreshing = false;
            RefreshSchedule();
        }

        private void ToggleAddAirliner()
        {
            IsAddingAirliner = !IsAddingAirliner;
            AirlinerToAdd = null;
            OnPropertyChanged(nameof(EligibleAirliners));
            OnPropertyChanged(nameof(HasEligibleAirliners));
        }

        private void ConfirmAddAirliner()
        {
            if (AirlinerToAdd == null)
                return;

            Airliner added = AirlinerToAdd;
            OperationResult result = _routeService.Assign(_route, added);

            if (!result.Success)
            {
                CheckText = result.Reason;
                return;
            }

            IsAddingAirliner = false;
            AirlinerToAdd = null;

            RebuildAirliners();
            SelectRow(Airliners.FirstOrDefault(r => r.Airliner == added));
        }

        private void ConfirmRemoveAirliner()
        {
            if (_removalCandidate == null)
                return;

            Airliner removed = _removalCandidate.Airliner;
            bool wasSelected = _selectedRow != null && _selectedRow.Airliner == removed;

            _routeService.Unassign(_route, removed);
            RemovalCandidate = null;

            RebuildAirliners();

            if (wasSelected)
                SelectRow(Airliners.FirstOrDefault());
            else
                RefreshSchedule();
        }

        // Private funcs - selected airliner details

        private void RefreshDetails()
        {
            Airliner airliner = _selectedRow?.Airliner;

            if (airliner == null)
            {
                RotationText = null;
                RotationSegments = new List<BarSegment>();
                CruiseText = RangeText = TurnaroundText = MaxPerDayText = null;
                RangeIsOk = true;
                CabinTiles = new List<PlannerCabinTile>();
                return;
            }

            TimeSpan flight = RouteSchedule.GetFlightDuration(_route.Origin, _route.Destination, airliner);
            TimeSpan turn = RouteSchedule.DefaultTurnaround;
            TimeSpan total = flight + turn + flight + turn;

            Brush outbound = ThemeBrushes.Get("SecondaryBrush");
            Brush inbound = ThemeBrushes.Get("SecondaryColorL20");
            Brush ground = ThemeBrushes.Get("ControlBorderBrush");

            RotationText = ScheduleFormatting.Duration(total);
            RotationSegments = new List<BarSegment>
            {
                new BarSegment(flight.TotalMinutes, outbound, null, "Out " + ScheduleFormatting.Duration(flight)),
                new BarSegment(turn.TotalMinutes, ground, null, "Turn " + (int)turn.TotalMinutes),
                new BarSegment(flight.TotalMinutes, inbound, null, "Back " + ScheduleFormatting.Duration(flight)),
                new BarSegment(turn.TotalMinutes, ground, null, "Turn " + (int)turn.TotalMinutes)
            };

            CruiseText = $"{airliner.Model.CruisingSpeed:N0} km/h";
            RangeText = $"{airliner.Model.maxRange:N0} / {_route.Distance:N0} km";
            RangeIsOk = airliner.Model.maxRange >= _route.Distance;
            TurnaroundText = $"{(int)turn.TotalMinutes} min (fixed)";
            MaxPerDayText = $"{(int)(TimeSpan.FromDays(1).TotalMinutes / total.TotalMinutes)} round trips";

            CabinTiles = CabinClassInfo.AllClasses.Select(c =>
            {
                bool locked = !_route.Owner.UnlockedCabinClasses.Contains(c);
                int seats = airliner.GetSeats(c);

                return new PlannerCabinTile
                {
                    Code = CabinClassInfo.Code(c),
                    Name = CabinClassInfo.Label(c),
                    IsLocked = locked,
                    HasSeats = seats > 0,
                    SeatsText = locked ? "locked" : seats > 0 ? seats.ToString("N0") : "-"
                };
            }).ToList();
        }

        private void RefreshPatterns()
        {
            Airliner airliner = _selectedRow?.Airliner;

            if (airliner == null)
            {
                Patterns = new List<PlannerPattern>();
                return;
            }

            Patterns = _route.ScheduledFlights
                .Where(s => s.AssignedAirliner == airliner)
                .GroupBy(s => s.Outbound.DepartureTime)
                .OrderBy(g => g.Key)
                .Select(g => new PlannerPattern
                {
                    DaysText = ScheduleFormatting.Days(g.Select(s => s.Outbound.DepartureDay)),
                    TimeText = ScheduleFormatting.Clock(g.Key),
                    LegsText = DescribeRoundTrip(g.First()),
                    Schedules = g.ToList()
                })
                .ToList();
        }

        /// <summary>"EHAM 08:00 to EGCR 09:05, back 09:35 to 10:40".</summary>
        private string DescribeRoundTrip(RouteSchedule schedule)
        {
            TimeSpan start = schedule.Outbound.DepartureTime;
            TimeSpan flight = schedule.Outbound.FlightDuration;
            TimeSpan turn = schedule.TurnaroundTime;

            return $"{schedule.Outbound.Origin.ICAO} {ScheduleFormatting.Clock(start)} to {schedule.Outbound.Destination.ICAO} {ScheduleFormatting.Clock(start + flight)}, "
                 + $"back {ScheduleFormatting.Clock(start + flight + turn)} to {ScheduleFormatting.Clock(start + flight + turn + flight)}";
        }

        // Private funcs - the schedule being built

        /// <summary>Everything that depends on the airliner + days + time together.</summary>
        private void RefreshSchedule()
        {
            Airliner airliner = _selectedRow?.Airliner;
            IReadOnlyList<DayOfWeek> days = SelectedDays;

            RefreshSuggestions(airliner, days);
            RefreshLegs(airliner);
            RefreshCheck(airliner, days);
            RefreshPreview(airliner, days);
            RefreshMarket(airliner, days.Count);
        }

        private void RefreshSuggestions(Airliner airliner, IReadOnlyList<DayOfWeek> days)
        {
            if (airliner == null || days.Count == 0)
            {
                Suggestions = new List<PlannerSuggestion>();
                return;
            }

            Suggestions = _route.GetFreeDepartureSlots(airliner, days, SuggestionCount, TimeSpan.Zero)
                .Select((time, index) => new PlannerSuggestion
                {
                    Time = time,
                    Text = ScheduleFormatting.Clock(time) + (index == 0 ? "  first free" : string.Empty),
                    IsActive = time == _departureTime
                })
                .ToList();
        }

        private void RefreshLegs(Airliner airliner)
        {
            if (airliner == null)
            {
                LegOutText = TurnText = LegBackText = ReadyText = null;
                return;
            }

            TimeSpan flight = RouteSchedule.GetFlightDuration(_route.Origin, _route.Destination, airliner);
            TimeSpan turn = RouteSchedule.DefaultTurnaround;
            TimeSpan start = _departureTime;

            string origin = _route.Origin.ICAO;
            string destination = _route.Destination.ICAO;

            LegOutText = $"{origin} {ScheduleFormatting.Clock(start)} > {destination} {ScheduleFormatting.Clock(start + flight)}";
            TurnText = $"turn {(int)turn.TotalMinutes}";
            LegBackText = $"{destination} {ScheduleFormatting.Clock(start + flight + turn)} > {origin} {ScheduleFormatting.Clock(start + flight + turn + flight)}";
            ReadyText = $"ready again {ScheduleFormatting.Clock(start + flight + turn + flight + turn)}";
        }

        private void RefreshCheck(Airliner airliner, IReadOnlyList<DayOfWeek> days)
        {
            if (airliner == null || days.Count == 0)
            {
                CanAdd = false;
                CheckText = null;
                AddLabel = "Add round trips";
                return;
            }

            IReadOnlyList<(DayOfWeek Day, string Reason)> failures = _route.CheckSchedules(airliner, days, _departureTime);

            CanAdd = failures.Count == 0;
            CheckText = Describe(failures);
            AddLabel = days.Count == 1 ? "Add 1 round trip" : $"Add {days.Count} round trips";
        }

        private static string Describe(IReadOnlyList<(DayOfWeek Day, string Reason)> failures)
        {
            if (failures.Count == 0)
                return null;

            return string.Join("  ", failures
                .GroupBy(f => f.Reason)
                .Select(g => $"{ScheduleFormatting.Days(g.Select(f => f.Day))}: {g.Key}"));
        }

        private void RefreshPreview(Airliner airliner, IReadOnlyList<DayOfWeek> days)
        {
            List<TimetableItem> items = new List<TimetableItem>();

            if (airliner != null)
            {
                foreach (RouteSchedule schedule in _route.GetAirlinerSchedules(airliner))
                {
                    bool onThisRoute = _route.ScheduledFlights.Contains(schedule);
                    string origin = schedule.Outbound.Origin.ICAO;
                    string destination = schedule.Outbound.Destination.ICAO;

                    items.AddRange(RotationBlocks(schedule.Outbound.DepartureDay, schedule.Outbound.DepartureTime.TotalMinutes,
                        schedule.Outbound.FlightDuration, schedule.TurnaroundTime, false, onThisRoute,
                        origin + "-" + destination, destination + "-" + origin, schedule.AssignedAirliner.Registration.ReturnValue,
                        onThisRoute ? string.Empty : " (another route)"));
                }

                TimeSpan flight = RouteSchedule.GetFlightDuration(_route.Origin, _route.Destination, airliner);

                foreach (DayOfWeek day in days)
                {
                    items.AddRange(RotationBlocks(day, _departureTime.TotalMinutes, flight, RouteSchedule.DefaultTurnaround, true, true,
                        _route.Origin.ICAO + "-" + _route.Destination.ICAO, _route.Destination.ICAO + "-" + _route.Origin.ICAO,
                        airliner.Registration.ReturnValue, " (will be added)"));
                }
            }

            PreviewItems = items;
        }

        /// <summary>
        /// One round trip as four blocks: outbound, turnaround, inbound, turnaround. Both flights share one
        /// colour (they are the same round trip); the flight blocks carry their name ("EHAM-EGCR", clipped
        /// when the block is too small) and a tooltip with the name, duration and aircraft registration.
        /// </summary>
        private static IEnumerable<TimetableItem> RotationBlocks(DayOfWeek day, double startMinutes, TimeSpan flight, TimeSpan turn,
            bool isNew, bool onThisRoute, string outName, string backName, string registration, string note)
        {
            Brush flightFill, turnFill;
            Brush stroke = null;

            if (isNew)
            {
                flightFill = ThemeBrushes.Get("WarningColor", 0.75);
                turnFill = ThemeBrushes.Get("WarningColor", 0.2);
                stroke = ThemeBrushes.Get("WarningBrush");
            }
            else if (onThisRoute)
            {
                flightFill = ThemeBrushes.Get("SecondaryBrush");
                turnFill = ThemeBrushes.Get("ControlBorderBrush");
            }
            else
            {
                flightFill = ThemeBrushes.Get("LightAccentColor", 0.3);
                turnFill = ThemeBrushes.Get("LightAccentColor", 0.12);
            }

            string duration = ScheduleFormatting.Duration(flight);
            string turnaround = $"Turnaround, {(int)turn.TotalMinutes} min";

            double at = startMinutes;
            double[] lengths = { flight.TotalMinutes, turn.TotalMinutes, flight.TotalMinutes, turn.TotalMinutes };
            Brush[] fills = { flightFill, turnFill, flightFill, turnFill };
            string[] names = { outName, null, backName, null };
            string[] tips =
            {
                $"{outName}, {duration}, {registration}{note}",
                $"{turnaround}, {registration}{note}",
                $"{backName}, {duration}, {registration}{note}",
                $"{turnaround}, {registration}{note}"
            };

            for (int i = 0; i < lengths.Length; i++)
            {
                yield return new TimetableItem
                {
                    Day = day,
                    StartMinutes = at,
                    DurationMinutes = lengths[i],
                    Text = names[i],
                    Fill = fills[i],
                    Stroke = stroke,
                    IsGhost = isNew,
                    ToolTipText = tips[i]
                };

                at += lengths[i];
            }
        }

        private void RefreshMarket(Airliner airliner, int selectedDayCount)
        {
            int newTrips = CanAdd && airliner != null ? selectedDayCount : 0;

            List<PlannerMarketRow> market = new List<PlannerMarketRow>();
            List<PlannerImpactRow> impact = new List<PlannerImpactRow>();
            List<string> warnings = new List<string>();
            List<string> notes = new List<string>();

            foreach (CabinClass cabin in CabinClassInfo.AllClasses.Where(c => _route.Owner.UnlockedCabinClasses.Contains(c)))
            {
                int own = RouteMarketAnalysis.GetWeeklySeats(_route, cabin);
                int competitors = RouteMarketAnalysis.GetCompetitorWeeklySeats(_route, cabin);
                double demand = RouteMarketAnalysis.GetWeeklyBaseDemand(_weeklyDemandTotal, cabin);

                // Each added round trip flies two legs, each with this cabin's seats - but only if the route offers the cabin.
                int added = newTrips > 0 && _route.IsClassEnabled(cabin) ? newTrips * 2 * airliner.GetSeats(cabin) : 0;
                int ownAfter = own + added;
                int allAfter = ownAfter + competitors;
                string code = CabinClassInfo.Code(cabin);

                market.Add(new PlannerMarketRow
                {
                    Code = code,
                    YourSeats = own.ToString("N0"),
                    CompetitorSeats = competitors.ToString("N0"),
                    Demand = demand.ToString("N0")
                });

                impact.Add(new PlannerImpactRow
                {
                    Code = code,
                    YourSeatsText = added > 0 ? $"{own:N0} to {ownAfter:N0}" : own.ToString("N0"),
                    DeltaText = added > 0 ? $"+{added:N0}" : string.Empty,
                    AllSeatsText = $"{allAfter:N0} vs {demand:N0}"
                });

                // Only judge cabins someone actually sells: an unused cabin with demand is not a warning.
                if (allAfter <= 0)
                    continue;

                string cabinLabel = CabinClassInfo.Label(cabin);

                switch (RouteMarketAnalysis.GetSupplyLevel(allAfter, demand))
                {
                    case SupplyLevel.Oversupplied:
                        warnings.Add($"{cabinLabel}: seats across all airlines would be above {RouteMarketAnalysis.OversuppliedRatio * 100:0}% of demand ({allAfter:N0} vs {demand:N0}). Expect low load factors for everyone.");
                        break;
                    case SupplyLevel.NoDemand:
                        warnings.Add($"{cabinLabel}: no passenger demand is recorded between these airports.");
                        break;
                    case SupplyLevel.Undersupplied:
                        notes.Add($"{cabinLabel}: seats across all airlines would be below {RouteMarketAnalysis.UndersuppliedRatio * 100:0}% of demand ({allAfter:N0} vs {demand:N0}), so many passengers go unserved.");
                        break;
                }
            }

            MarketRows = market;
            ImpactRows = impact;

            SupplyNoticeSeverity = warnings.Count > 0 ? NoticeSeverity.Warning : NoticeSeverity.Info;
            SupplyNoticeText = string.Join("  ", warnings.Concat(notes));
        }

        // Command handling

        private void Add()
        {
            Airliner airliner = _selectedRow?.Airliner;
            IReadOnlyList<DayOfWeek> days = SelectedDays;

            if (airliner == null || days.Count == 0)
                return;

            IReadOnlyList<(DayOfWeek Day, string Reason)> failures = _routeService.AddRoundTrips(_route, airliner, days, _departureTime);

            if (failures.Count > 0)
            {
                CheckText = Describe(failures);
                return;
            }

            // Added: refresh the lists that count flights, and move on to the next free time so several
            // round trips can be added one after another without re-entering the time.
            RebuildAirliners();
            SelectRow(Airliners.FirstOrDefault(r => r.Airliner == airliner));
        }

        private void RemovePattern(object parameter)
        {
            if (!(parameter is PlannerPattern pattern))
                return;

            _routeService.RemoveRoundTrips(_route, pattern.Schedules);

            RebuildAirliners();
            SelectRow(Airliners.FirstOrDefault(r => _selectedRow != null && r.Airliner == _selectedRow.Airliner));
        }
    }
}
