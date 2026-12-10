using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>The one implementation of <see cref="IServiceLevelService"/>. Stateless.</summary>
    public class ServiceLevelService : IServiceLevelService
    {
        public string CheckCreate(Airline airline, string name)
        {
            return CheckNames(airline.ServiceLevels.Select(l => l.Name).Concat(new[] { name }));
        }

        public OperationResult<ServiceLevel> Create(Airline airline, string name, ServiceLevel copyFrom)
        {
            string problem = CheckCreate(airline, name);
            if (problem != null)
                return OperationResult<ServiceLevel>.Fail(problem);

            ServiceLevel level = copyFrom.CopyAs(Guid.NewGuid().ToString("N"), name.Trim());
            airline.ServiceLevels = airline.ServiceLevels.Concat(new[] { level }).ToList();

            return OperationResult<ServiceLevel>.Ok(level);
        }

        public string CheckSave(Airline airline, IReadOnlyList<ServiceLevel> edited)
        {
            return CheckNames(Merge(airline, edited).Select(l => l.Name));
        }

        public OperationResult Save(Airline airline, IReadOnlyList<ServiceLevel> edited)
        {
            string problem = CheckSave(airline, edited);
            if (problem != null)
                return OperationResult.Fail(problem);

            airline.ServiceLevels = Merge(airline, edited)
                .Select(l => l.CopyAs(l.Id, l.Name.Trim()))
                .ToList();

            return OperationResult.Ok();
        }

        public string CheckDelete(Airline airline, ServiceLevel level, ServiceLevel moveTo)
        {
            if (level.IsStandard)
                return "The Standard level cannot be deleted.";

            if (moveTo == null || moveTo.Id == level.Id || airline.ServiceLevels.All(l => l.Id != moveTo.Id))
                return "Choose another level for its routes.";

            return null;
        }

        public OperationResult Delete(Airline airline, ServiceLevel level, ServiceLevel moveTo)
        {
            string problem = CheckDelete(airline, level, moveTo);
            if (problem != null)
                return OperationResult.Fail(problem);

            // Routes first: a route is never left pointing at a level that is gone
            foreach (Route route in GetRoutes(airline, level))
                route.ServiceLevelId = moveTo.Id;

            airline.ServiceLevels = airline.ServiceLevels.Where(l => l.Id != level.Id).ToList();

            return OperationResult.Ok();
        }

        public OperationResult Assign(Route route, ServiceLevel level)
        {
            if (route.Owner.ServiceLevels.All(l => l.Id != level.Id))
                return OperationResult.Fail($"{route.Owner.Name} has no service level called {level.Name}.");

            route.ServiceLevelId = level.Id;

            return OperationResult.Ok();
        }

        public IReadOnlyList<Route> GetRoutes(Airline airline, ServiceLevel level)
        {
            return GameData.Instance.Routes
                .Where(r => r.Owner == airline && r.ServiceLevelId == level.Id)
                .ToList();
        }

        public int GetCrew(ServiceLevel level, AircraftModel model)
        {
            int typical = model.CabinCrew;
            if (typical <= 0)
                return 0;

            switch (level.Crew)
            {
                case CabinCrewLevel.None: return 0;
                case CabinCrewLevel.Reduced: return typical - 1;
                case CabinCrewLevel.Extra: return typical + 1;
                default: return typical;
            }
        }

        public double GetAppeal(ServiceLevel level, CabinClass cabinClass)
        {
            double stars = 3.0;

            switch (level.Crew)
            {
                case CabinCrewLevel.None: stars -= 1.0; break;
                case CabinCrewLevel.Reduced: stars -= 0.5; break;
                case CabinCrewLevel.Extra: stars += 0.5; break;
            }

            switch (level.GetCatering(cabinClass))
            {
                case CateringLevel.None: stars -= 0.5; break;
                case CateringLevel.Full: stars += 1.0; break;
            }

            return Math.Max(1.0, Math.Min(5.0, stars));
        }

        public double GetAverageAppeal(Airline airline, ServiceLevel level)
        {
            return WeighByDemand(airline, cabin => GetAppeal(level, cabin));
        }

        public Price GetCrewCostPerPassengerHour(Airline airline, ServiceLevel level)
        {
            // An airliner without seats (cargo) carries no passengers to share the crew over
            List<double> crewPerSeat = new FleetService().GetFleet(airline)
                .Select(a => new { a.Model, Seats = GetTotalSeats(a) })
                .Where(a => a.Seats > 0)
                .Select(a => (double)GetCrew(level, a.Model) / a.Seats)
                .ToList();

            if (crewPerSeat.Count == 0)
                return null;

            // One multiplication, because Price rounds to cents on every operation
            CostEnvironment environment = FlightInputs.GetCostEnvironment(GameState.Instance.CurrentDate);
            return environment.Rates.CabinCrewHourly
                * (crewPerSeat.Average() * environment.GetFactor(CostCategory.CabinCrew));
        }

        public Price GetCateringCostPerPassenger(Airline airline, ServiceLevel level)
        {
            CostEnvironment environment = FlightInputs.GetCostEnvironment(GameState.Instance.CurrentDate);
            double levelFactor = WeighByDemand(airline,
                cabin => environment.Rates.CateringLevelFactor[level.GetCatering(cabin)]);

            return environment.Rates.CateringPerPassenger
                * (levelFactor * environment.GetFactor(CostCategory.Catering));
        }

        // The average of a per-cabin figure over the unlocked cabins, weighted by who wants which
        private static double WeighByDemand(Airline airline, Func<CabinClass, double> getValue)
        {
            double total = airline.UnlockedCabinClasses.Sum(c => DemandAllocationEngine._classDemandShare[c]);

            return airline.UnlockedCabinClasses.Sum(c => getValue(c) * DemandAllocationEngine._classDemandShare[c]) / total;
        }

        private static int GetTotalSeats(Airliner airliner)
        {
            return Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>().Sum(c => airliner.GetSeats(c));
        }

        // The airline's levels in their own order, each replaced by its edited version if there is one
        private static List<ServiceLevel> Merge(Airline airline, IReadOnlyList<ServiceLevel> edited)
        {
            return airline.ServiceLevels
                .Select(level => edited.FirstOrDefault(e => e.Id == level.Id) ?? level)
                .ToList();
        }

        private static string CheckNames(IEnumerable<string> names)
        {
            List<string> trimmed = names.Select(n => (n ?? string.Empty).Trim()).ToList();

            if (trimmed.Any(n => n.Length == 0))
                return "A service level needs a name.";

            if (trimmed.Distinct(StringComparer.CurrentCultureIgnoreCase).Count() != trimmed.Count)
                return "Two service levels cannot have the same name.";

            return null;
        }
    }
}
