using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
// Aliased: within this class, the unqualified name "RouteStatistics" resolves to the RouteStatistics
// property below rather than the type, since C# prioritizes member lookup over type names in
// expression context - the alias lets RouteStatisticsType.Aggregate(...) unambiguously mean the type.
using RouteStatisticsType = AeroDynasty.Core.Models.RouteModels.RouteStatistics;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Models.RouteModels
{
    public class Route : _BaseModel
    {
        // Private vars
        private Airport _origin;
        private Airport _destination;
        private Airline _owner;
        private readonly Dictionary<CabinClass, Price> _ticketPrices = new Dictionary<CabinClass, Price>();
        private readonly Dictionary<CabinClass, CabinClassAvailability> _classAvailability = new Dictionary<CabinClass, CabinClassAvailability>();
        private ObservableCollection<RouteSchedule> _scheduledFlights;
        private ObservableCollection<Airliner> _assignedAirliners;

        // How much more than Economy's target rate each class commands - loosely modeled on
        // real-world fare ratios, not derived from any actual data. Retune freely; only used to seed a
        // sane starting TargetTicketPrice/TicketPrice for classes the player hasn't priced themselves.
        private static readonly Dictionary<CabinClass, double> _targetPriceMultiplierByClass = new Dictionary<CabinClass, double>
        {
            { CabinClass.Economy, 1.0 },
            { CabinClass.PremiumEconomy, 1.6 },
            { CabinClass.Business, 2.8 },
            { CabinClass.First, 4.5 },
        };

        // Pricing constants - tunable. Mirrors RouteDemand's convention of keeping its own weight
        // tables inline rather than in a shared utility.
        private const double _baseFare = 25.0; // Flat per-ticket cost baked in regardless of distance (fees, ground handling, etc.)
        private const double _basePerKmRate = 0.09; // $/km at the reference fuel price
        private const double _referenceFuelPrice = 1.0; // CurrentFuelPrice this per-km rate is calibrated against (roughly the game's 1980s-90s level)
        private const double _minFuelPriceMultiplier = 0.6; // Clamped so the ~0.04-2.55 range CurrentFuelPrice takes across the game's timeline doesn't swing suggested prices 60x+ - felt as a nudge, not a shock
        private const double _maxFuelPriceMultiplier = 1.8;

        // Market-size multiplier for TargetTicketPrice - the inverse of RouteDemand's size weighting.
        // RouteDemand uses airport size as a proxy for market SIZE (bigger = more demand); here it's a
        // proxy for competition (bigger hubs are more competitive/cheaper per seat, small/quiet
        // airports command a scarcity premium).
        private static readonly Dictionary<Enums.AirportSize, double> _marketSizePriceWeights = new Dictionary<Enums.AirportSize, double>
        {
            { Enums.AirportSize.Smallest, 1.5 },
            { Enums.AirportSize.VerySmall, 1.35 },
            { Enums.AirportSize.Small, 1.2 },
            { Enums.AirportSize.Medium, 1.0 },
            { Enums.AirportSize.Large, 0.9 },
            { Enums.AirportSize.VeryLarge, 0.8 },
            { Enums.AirportSize.Largest, 0.75 },
        };

        // Price elasticity per airport type - how sharply demand falls off as TicketPrice rises above
        // TargetTicketPrice. Higher = more price-sensitive. Domestic/short-haul travelers are assumed
        // more price-sensitive than international/business travelers. Keyed off the type of the airport
        // a flight is going to, the same convention RouteDemand uses for its own type weighting.
        private static readonly Dictionary<Enums.AirportType, double> _elasticityByType = new Dictionary<Enums.AirportType, double>
        {
            { Enums.AirportType.Domestic, 2.0 },
            { Enums.AirportType.Regional, 1.6 },
            { Enums.AirportType.International, 1.1 },
        };

        // Public vars
        public double Distance { get => GeoUtilities.CalculateDistance(Origin.Coordinates, Destination.Coordinates); }
        public string Name { get => (Origin?.ICAO ?? string.Empty) + " - " + (Destination?.ICAO ?? string.Empty); }
        public Airline Owner { get => _owner; }

        private string _serviceLevelId = ServiceLevel.StandardId;

        /// <summary>Which of the owner's service levels this route flies with; set it through ServiceLevelService.</summary>
        public string ServiceLevelId
        {
            get => _serviceLevelId;
            internal set
            {
                _serviceLevelId = value;
                OnPropertyChanged(nameof(ServiceLevelId));
                OnPropertyChanged(nameof(ServiceLevel));
            }
        }

        public ServiceLevel ServiceLevel => Owner.GetServiceLevel(ServiceLevelId);

        /// <summary>
        /// What passengers are expected to be willing to pay on average for Economy on this route,
        /// given its distance, current fuel price, and the origin/destination airports' market size.
        /// Purely advisory (e.g. for UI display) - does not clamp or affect <see cref="GetTicketPrice"/>
        /// itself. See <see cref="GetTargetTicketPrice"/> for the other 3 classes' equivalents.
        /// </summary>
        public Price TargetTicketPrice => GetTargetTicketPrice(CabinClass.Economy);

        /// <summary>
        /// Same as <see cref="TargetTicketPrice"/> but for a specific cabin class - Economy's own base
        /// rate scaled by that class's multiplier (see _targetPriceMultiplierByClass).
        /// </summary>
        public Price GetTargetTicketPrice(CabinClass cabinClass)
        {
            return GetTargetTicketPrice(Origin, Destination, cabinClass, GameData.Instance.GlobalModifiers.CurrentFuelPrice);
        }

        /// <summary>
        /// The market rate for a city pair, whether or not anyone has a route on it - the single
        /// implementation of the formula. The fuel price is passed in because the live one moves while
        /// a day's flights are being worked out (known bug #64): the simulation and the route estimate
        /// hand in the price their cost environment was taken with.
        /// </summary>
        public static Price GetTargetTicketPrice(Airport origin, Airport destination, CabinClass cabinClass, Price fuelPrice)
        {
            double fuelMultiplier = Math.Min(_maxFuelPriceMultiplier, Math.Max(_minFuelPriceMultiplier,
                fuelPrice.Amount / _referenceFuelPrice));

            double marketMultiplier = (_marketSizePriceWeights[origin.PassengerSize] + _marketSizePriceWeights[destination.PassengerSize]) / 2;

            double distance = GeoUtilities.CalculateDistance(origin.Coordinates, destination.Coordinates);
            double economyRate = (_baseFare + _basePerKmRate * fuelMultiplier * distance) * marketMultiplier;

            // Scale by the cumulative inflation index so the advisory/target rate keeps pace with
            // inflation for everyone - this is what keeps a player who has researched
            // "inflation_indexed_pricing" (and so is escalating their own fares) still aligned with
            // the market instead of drifting above it. Index is 1.0 until the first January compound.
            return new Price(economyRate * _targetPriceMultiplierByClass[cabinClass] * GameData.Instance.GlobalModifiers.InflationIndex);
        }

        /// <summary>
        /// Fraction of Economy's shared daily demand pool (see GameTasks.CalculateRouteExecutions) this
        /// route is allowed to draw from, based on how <see cref="GetTicketPrice"/> compares to
        /// <see cref="GetTargetTicketPrice"/>, for Economy specifically. See
        /// <see cref="GetDemandMultiplier"/> for the other 3 classes' equivalents.
        /// </summary>
        public double DemandMultiplier => GetDemandMultiplier(CabinClass.Economy);

        /// <summary>
        /// Same as <see cref="DemandMultiplier"/> but for a specific cabin class. 1.0 at or below that
        /// class's target price (underpricing never grows the pool - it only wins a bigger share
        /// against other flights, see DemandAllocationEngine), falling off toward 0 the more overpriced
        /// the route is for that class.
        /// </summary>
        public double GetDemandMultiplier(CabinClass cabinClass) => GetDemandMultiplier(cabinClass, GetTicketPrice(cabinClass));

        /// <summary>
        /// The same factor as <see cref="GetDemandMultiplier(CabinClass)"/>, but for a price the player
        /// is merely considering rather than the one currently set - so the price popup can show "demand
        /// captured" while typing, without changing the route. A route flies both ways, and the two can
        /// react differently, so this is the average of its two directions.
        /// </summary>
        public double GetDemandMultiplier(CabinClass cabinClass, Price ticketPrice)
        {
            return (GetDemandMultiplier(cabinClass, ticketPrice, Destination)
                  + GetDemandMultiplier(cabinClass, ticketPrice, Origin)) / 2;
        }

        /// <summary>
        /// The factor for one flight towards <paramref name="flightDestination"/> (either end of the
        /// route), at today's market rate.
        /// </summary>
        public double GetDemandMultiplier(CabinClass cabinClass, Price ticketPrice, Airport flightDestination)
        {
            return GetDemandMultiplierAtRate(GetTargetTicketPrice(cabinClass), ticketPrice, flightDestination);
        }

        /// <summary>
        /// The same factor against a given market rate, without needing a route - what the simulation
        /// and the route estimate use. This is the single implementation of the formula. How sharply it
        /// falls depends on the airport flown to, not on which way round the route was opened.
        /// </summary>
        public static double GetDemandMultiplierAtRate(Price marketRate, Price ticketPrice, Airport flightDestination)
        {
            if (ticketPrice == null || ticketPrice.Amount <= 0)
                return 0;

            double priceRatio = marketRate.Amount / ticketPrice.Amount;
            double elasticity = _elasticityByType[flightDestination.Type];

            return Math.Min(1.0, Math.Pow(priceRatio, elasticity));
        }
        public Airport Origin
        {
            get => _origin;
            set
            {
                _origin = value;
                OnPropertyChanged(nameof(Origin));
            }
        }
        public Airport Destination
        {
            get => _destination;
            set
            {
                _destination = value;
                OnPropertyChanged(nameof(Destination));
            }
        }
        /// <summary>
        /// Economy's ticket price - kept as a simple property (rather than requiring
        /// GetTicketPrice(CabinClass.Economy) everywhere) since Economy is the one class guaranteed to
        /// exist/be enabled, and plenty of existing code only cares about "the" fare. See
        /// GetTicketPrice/SetTicketPrice for the other 3 classes.
        /// </summary>
        public Price TicketPrice
        {
            get => GetTicketPrice(CabinClass.Economy);
            set => SetTicketPrice(CabinClass.Economy, value);
        }

        public Price GetTicketPrice(CabinClass cabinClass) => _ticketPrices[cabinClass];

        public void SetTicketPrice(CabinClass cabinClass, Price price)
        {
            _ticketPrices[cabinClass] = price;
            OnPropertyChanged(nameof(TicketPrice));
        }

        /// <summary>
        /// Whether this route offers a class at all - a route-level business decision the player
        /// controls directly (e.g. a budget carrier choosing not to offer First even where otherwise
        /// possible), independent of whether the assigned aircraft actually has seats configured for it
        /// (see Airliner.GetSeats) - both have to be true for a class to carry any passengers.
        /// Economy defaults enabled, the other 3 default disabled (see the constructor) - which is also
        /// what makes "only Economy exists yet" the natural starting state without needing the planned
        /// technology-unlock-by-year system built yet: nothing stops a class from being enabled early,
        /// the player just has no reason to before that class exists in the fleet/market.
        ///
        /// Backed by a CabinClassAvailability (_PeriodModel, the same StartDate/EndDate/IsActive shape
        /// Airport/AircraftModel already use for their own year-gated availability) rather than a plain
        /// bool - see CabinClassAvailability's doc comment for why: it's a placeholder for the planned
        /// technology-unlock-by-year system, so that system can later set StartDate to a real unlock
        /// year instead of anything here needing to change.
        /// </summary>
        public bool IsClassEnabled(CabinClass cabinClass) => _classAvailability[cabinClass].IsActive;

        /// <summary>
        /// Manual on/off toggle (from the Edit Route popup) - until the technology-unlock system exists,
        /// "enabled" means "the player turned it on", modeled as an always-active period starting
        /// DateTime.MinValue (so it reads as active immediately, not just from today onward) or a
        /// period that can never be active (Start == End) when turned off. CheckIsActive is called
        /// immediately rather than waiting for the next daily sweep, since a player toggling this
        /// expects the change to show up right away, not up to a day later.
        /// </summary>
        public void SetClassEnabled(CabinClass cabinClass, bool enabled)
        {
            // A class can only be turned on once the owning airline has researched it (Economy is
            // always available). Turning a class off is always allowed.
            if (enabled && cabinClass != CabinClass.Economy && !Owner.UnlockedCabinClasses.Contains(cabinClass))
                return;

            CabinClassAvailability availability = _classAvailability[cabinClass];
            availability.SetPeriod(enabled ? DateTime.MinValue : DateTime.MaxValue, DateTime.MaxValue);
            availability.CheckIsActive(GameState.Instance.CurrentDate);

            OnPropertyChanged(nameof(IsClassEnabled));
        }

        /// <summary>
        /// Re-evaluates every class' availability against the current game date - called daily by
        /// GameTasks.CheckIsActive, same as Airport/AircraftModel's own CheckIsActiveForAllAsync sweep.
        /// A no-op today (nothing changes StartDate over time except SetClassEnabled, which already
        /// re-checks itself immediately), but is what makes the future technology-unlock system "just
        /// work" the moment it starts setting StartDate to a real year - no per-route wiring needed.
        /// </summary>
        internal void CheckClassAvailability(DateTime currentDate)
        {
            foreach (CabinClassAvailability availability in _classAvailability.Values)
                availability.CheckIsActive(currentDate);
        }

        public ObservableCollection<RouteSchedule> ScheduledFlights
        {
            get => _scheduledFlights;
            private set
            {
                _scheduledFlights = value;
                OnPropertyChanged(nameof(ScheduledFlights));
            }
        }
        public ObservableCollection<Airliner> AssignedAirliners
        {
            get => _assignedAirliners;
            private set
            {
                _assignedAirliners = value;
                OnPropertyChanged(nameof(AssignedAirliners));
            }
        }
        /// <summary>
        /// Rolled up from every ScheduledFlights entry's own Statistics (see RouteSchedule.Statistics,
        /// the real, independently-updated source of truth) rather than being tracked here directly -
        /// each flight's own performance shouldn't get lost in a route-wide blend, and this way the
        /// route-level view is always exactly consistent with the sum of its flights, never a
        /// separately-drifting parallel accumulator. Computed fresh on each access; cheap given a
        /// route realistically has a handful of scheduled flights, not thousands.
        /// </summary>
        public RouteStatistics RouteStatistics
        {
            get => RouteStatisticsType.Aggregate(ScheduledFlights.Select(s => s.Statistics));
        }

        // Constructor
        public Route(Airport origin, Airport destination, Airline owner, Price ticketPrice)
        {
            Origin = origin;
            Destination = destination;
            _owner = owner;
            ScheduledFlights = new ObservableCollection<RouteSchedule>();
            AssignedAirliners = new ObservableCollection<Airliner>();

            // Economy takes the caller's price and starts enabled - the other 3 classes seed from
            // their own computed target rate (a sane non-zero starting price rather than $0) but start
            // disabled, so "only Economy exists" is the default for every new route until the player
            // (or, later, the technology-unlock system) turns the others on.
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                _classAvailability[cabinClass] = new CabinClassAvailability();
                SetTicketPrice(cabinClass, cabinClass == CabinClass.Economy ? ticketPrice : GetTargetTicketPrice(cabinClass));
                SetClassEnabled(cabinClass, cabinClass == CabinClass.Economy);
            }
        }

        // Private funcs

        /// <summary>
        /// Why this airliner cannot fly this route, or null if it can (see the static overload, which
        /// holds the rule). Public so a screen can show it before anything is scheduled (the create-route
        /// preview); <see cref="EnsureAirlinerRequirementsMet"/> throws it for the scheduling path.
        /// </summary>
        public string GetAirlinerProblem(Airliner airliner)
        {
            return GetAirlinerProblem(Origin, Destination, airliner.Model);
        }

        /// <summary>
        /// Why an aircraft of this model cannot fly between these airports, or null if it can: the runway
        /// at either end is too short, or the pair is out of range. The reason names the specific
        /// requirement that failed - "range" and "runway length" look identical to the player as a
        /// rejected assignment otherwise. Static and by model, so it also answers for an aircraft that
        /// has not been bought and a route that does not exist yet. The one copy of this rule.
        /// </summary>
        public static string GetAirlinerProblem(Airport origin, Airport destination, AircraftModel model)
        {
            // Select minimum runway length
            int requiredRunwayLength = model.minRunwayLength;

            // Select longest runway at origin and destination
            int originMaxRunwayLength = origin.LongestRunwayLength;
            int destinationMaxRunwayLength = destination.LongestRunwayLength;

            if (requiredRunwayLength > originMaxRunwayLength)
            {
                return $"{origin.ICAO}'s longest runway ({originMaxRunwayLength}m) is too short for this airliner - it needs at least {requiredRunwayLength}m.";
            }

            if (requiredRunwayLength > destinationMaxRunwayLength)
            {
                return $"{destination.ICAO}'s longest runway ({destinationMaxRunwayLength}m) is too short for this airliner - it needs at least {requiredRunwayLength}m.";
            }

            // Select max range
            double maxRange = model.maxRange;
            double distance = GeoUtilities.CalculateDistance(origin.Coordinates, destination.Coordinates);

            if (maxRange < distance)
            {
                return $"This airliner's range ({maxRange:N0} km) is too short for this route ({distance:N0} km).";
            }

            return null;
        }

        /// <summary>
        /// Checks all the airliner requirements, throwing an ApplicationException naming the specific
        /// requirement that failed (see <see cref="GetAirlinerProblem"/>).
        /// </summary>
        /// <param name="newSchedule"></param>
        private void EnsureAirlinerRequirementsMet(RouteSchedule newSchedule)
        {
            string problem = GetAirlinerProblem(newSchedule.AssignedAirliner);

            if (problem != null)
                throw new ApplicationException(problem);
        }

        /// <summary>
        /// Finds an already-scheduled round trip that needs the same airliner at the same time as
        /// <paramref name="newSchedule"/>, or null if the airliner is free. By default every route is
        /// searched, not just this one - an airliner can be assigned to several routes, and the same
        /// airframe must not be in two places at once (known bug #44). Loading a save passes
        /// <paramref name="checkOtherRoutes"/> = false so an older save that already contains such a
        /// double booking still loads all of its flights.
        /// </summary>
        private (Route Route, RouteSchedule Schedule)? FindAirlinerConflict(RouteSchedule newSchedule, bool checkOtherRoutes)
        {
            IEnumerable<(Route Route, RouteSchedule Schedule)> booked = checkOtherRoutes
                ? GetAirlinerBookings(newSchedule.AssignedAirliner)
                : ScheduledFlights.Where(s => s.AssignedAirliner == newSchedule.AssignedAirliner).Select(s => (this, s));

            foreach ((Route route, RouteSchedule schedule) in booked)
            {
                if (schedule.ConflictsWith(newSchedule))
                    return (route, schedule);
            }

            return null;
        }

        /// <summary>
        /// Every round trip this airliner is scheduled for, on this route and on every other route
        /// (this route is always included even if it is not yet in GameData.Routes).
        /// </summary>
        private IEnumerable<(Route Route, RouteSchedule Schedule)> GetAirlinerBookings(Airliner airliner)
        {
            foreach (RouteSchedule schedule in ScheduledFlights.Where(s => s.AssignedAirliner == airliner))
                yield return (this, schedule);

            foreach (Route other in GameData.Instance.Routes.Where(r => r != this).ToList())
                foreach (RouteSchedule schedule in other.ScheduledFlights.Where(s => s.AssignedAirliner == airliner))
                    yield return (other, schedule);
        }

        private static string DescribeConflict((Route Route, RouteSchedule Schedule) conflict)
        {
            return $"This airliner is already flying {conflict.Route.Name} on {conflict.Schedule.Outbound.DepartureDay} from {conflict.Schedule.Outbound.DepartureTime:hh\\:mm}, which overlaps this time.";
        }


        // Public funcs
        public void AssignAirliner(Airliner airliner)
        {
            AssignedAirliners.Add(airliner);
        }

        /// <summary>
        /// Add a new scheduled round trip. Throws an ApplicationException whose message names the
        /// specific reason (airliner already flying at that time, runway too short, out of range).
        /// </summary>
        /// <param name="newSchedule"></param>
        /// <param name="checkOtherRoutes">false only when loading a save - see FindAirlinerConflict.</param>
        public void AddSchedule(RouteSchedule newSchedule, bool checkOtherRoutes = true)
        {
            // Check if the airliner is free during the new schedule
            (Route Route, RouteSchedule Schedule)? conflict = FindAirlinerConflict(newSchedule, checkOtherRoutes);
            if (conflict.HasValue)
            {
                throw new ApplicationException(DescribeConflict(conflict.Value));
            }

            // Check if airport requirements are met - throws with the specific reason if not
            EnsureAirlinerRequirementsMet(newSchedule);

            ScheduledFlights.Add(newSchedule);

        }

        /// <summary>
        /// Add a new scheduled round trip
        /// </summary>
        /// <param name="departureDay"></param>
        /// <param name="departureTime"></param>
        /// <param name="airliner"></param>
        public void AddSchedule(DayOfWeek departureDay, TimeSpan departureTime, Airliner airliner)
        {
            RouteSchedule newSchedule = new RouteSchedule(Origin, Destination, departureDay, departureTime, airliner);
            AddSchedule(newSchedule);
        }

        /// <summary>
        /// Schedules the same departure time for one airliner on several days, all or nothing: every day
        /// is checked first (against existing flights on every route and against the other new ones),
        /// and nothing is added unless every day passes. Returns the days that failed with the reason
        /// each did; an empty list means all of them were added.
        /// </summary>
        public IReadOnlyList<(DayOfWeek Day, string Reason)> AddSchedules(Airliner airliner, IEnumerable<DayOfWeek> days, TimeSpan departureTime)
        {
            List<RouteSchedule> accepted = new List<RouteSchedule>();
            List<(DayOfWeek Day, string Reason)> failures = EvaluateSchedules(airliner, days, departureTime, accepted);

            if (failures.Count == 0)
            {
                foreach (RouteSchedule schedule in accepted)
                    ScheduledFlights.Add(schedule);
            }

            return failures;
        }

        /// <summary>
        /// Dry run of <see cref="AddSchedules"/>: the days that would be rejected and why, without
        /// adding anything. Lets a screen show "this will not work, because ..." before the player presses Add.
        /// </summary>
        public IReadOnlyList<(DayOfWeek Day, string Reason)> CheckSchedules(Airliner airliner, IEnumerable<DayOfWeek> days, TimeSpan departureTime)
        {
            return EvaluateSchedules(airliner, days, departureTime, new List<RouteSchedule>());
        }

        /// <summary>Checks each day, filling <paramref name="accepted"/> with the ones that pass.</summary>
        private List<(DayOfWeek Day, string Reason)> EvaluateSchedules(Airliner airliner, IEnumerable<DayOfWeek> days, TimeSpan departureTime, List<RouteSchedule> accepted)
        {
            List<(DayOfWeek Day, string Reason)> failures = new List<(DayOfWeek Day, string Reason)>();

            foreach (DayOfWeek day in days.Distinct())
            {
                RouteSchedule candidate = new RouteSchedule(Origin, Destination, day, departureTime, airliner);

                try
                {
                    // Only the add path: loading a save goes through AddSchedule and is not judged here.
                    if (airliner.Owner != Owner)
                        throw new ApplicationException("This airliner belongs to another airline.");

                    (Route Route, RouteSchedule Schedule)? conflict = FindAirlinerConflict(candidate, true);
                    if (conflict.HasValue)
                        throw new ApplicationException(DescribeConflict(conflict.Value));

                    // Two of the new ones can only clash with each other if a round trip is longer than a day.
                    RouteSchedule clash = accepted.FirstOrDefault(a => a.ConflictsWith(candidate));
                    if (clash != null)
                        throw new ApplicationException($"This round trip overlaps the one on {clash.Outbound.DepartureDay} in the same selection.");

                    EnsureAirlinerRequirementsMet(candidate);
                    accepted.Add(candidate);
                }
                catch (ApplicationException ex)
                {
                    failures.Add((day, ex.Message));
                }
            }

            return failures;
        }

        /// <summary>
        /// Every round trip this airliner is scheduled for across all routes - what "how busy is this
        /// airliner" and "when is it free" have to be measured against, not just this route's own list.
        /// </summary>
        public IReadOnlyList<RouteSchedule> GetAirlinerSchedules(Airliner airliner)
        {
            return GetAirlinerBookings(airliner).Select(b => b.Schedule).ToList();
        }

        /// <summary>
        /// Suggests departure times at which one more round trip for this airliner would fit on every
        /// one of the given days: the earliest free time (on a 5 minute grid) at or after
        /// <paramref name="from"/>, then the next free time after a round trip placed there, and so on
        /// for up to <paramref name="count"/> suggestions. Considers the airliner's flights on every route.
        /// </summary>
        public IReadOnlyList<TimeSpan> GetFreeDepartureSlots(Airliner airliner, IEnumerable<DayOfWeek> days, int count, TimeSpan from)
        {
            const int step = 5;
            const int minutesPerDay = 24 * 60;

            List<int> dayIndexes = days.Select(RouteSchedule.DayIndex).Distinct().ToList();
            List<TimeSpan> slots = new List<TimeSpan>();

            if (dayIndexes.Count == 0 || airliner == null || count <= 0)
                return slots;

            int rotationMinutes = (int)RouteSchedule.GetRotationDuration(Origin, Destination, airliner).TotalMinutes;
            List<(int Start, int Length)> booked = GetAirlinerBookings(airliner)
                .Select(b => (b.Schedule.WeekStartMinutes, (int)b.Schedule.OccupiedDuration.TotalMinutes))
                .ToList();

            int minute = (int)Math.Ceiling(from.TotalMinutes / step) * step;

            while (minute < minutesPerDay && slots.Count < count)
            {
                bool freeOnEveryDay = dayIndexes.All(day =>
                    !booked.Any(b => RouteSchedule.IntervalsOverlap(day * minutesPerDay + minute, rotationMinutes, b.Start, b.Length)));

                if (freeOnEveryDay)
                {
                    slots.Add(TimeSpan.FromMinutes(minute));
                    // The next suggestion starts once a round trip placed here would be finished.
                    minute += (int)Math.Ceiling(rotationMinutes / (double)step) * step;
                }
                else
                {
                    minute += step;
                }
            }

            return slots;
        }

        public void RemoveAirliner(Airliner airliner)
        {
            // Create a list of flights associated with the airliner to remove
            var flightsToRemove = ScheduledFlights.Where(schedule => schedule.AssignedAirliner == airliner).ToList();

            // Remove those flights from the collection
            foreach (var flight in flightsToRemove)
            {
                ScheduledFlights.Remove(flight);
            }

            // Remove the airliner from assigned airliners list
            AssignedAirliners.Remove(airliner);
        }

        /// <summary>
        /// This route's share of passengers carried between its Origin/Destination pair, vs. every
        /// competing route (other airlines') on the same pair, whichever way round it was created (see
        /// RouteMarketAnalysis.GetCompetitorRoutes), for a given period - e.g.
        /// <c>route.GetMarketShare(s => s.CurrentMonth)</c> or <c>s => s.Last12Months</c>/<c>s => s.Ytd</c>,
        /// the three standard periods (see RouteStatistics). Returns 0-100; 0 if nobody (including
        /// this route) carried any passengers that period.
        /// </summary>
        public double GetMarketShare(Func<RouteStatistics, RouteStatisticsPeriod> period)
        {
            int myPassengers = period(RouteStatistics).Passengers;

            int competitorPassengers = RouteMarketAnalysis.GetCompetitorRoutes(this)
                .Sum(r => period(r.RouteStatistics).Passengers);

            int total = myPassengers + competitorPassengers;

            return total > 0 ? (double)myPassengers / total * 100 : 0;
        }
    }
}
