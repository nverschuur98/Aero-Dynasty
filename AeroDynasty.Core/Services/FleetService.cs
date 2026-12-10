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
    /// <summary>
    /// The one implementation of <see cref="IFleetService"/>. Stateless: it works on GameData and
    /// always acts for the airline it is given, never for "the player".
    /// </summary>
    public class FleetService : IFleetService
    {
        private const double _minutesPerWeek = 7 * 24 * 60;

        private readonly IRouteService _routeService = new RouteService();
        private readonly IFlightCostService _flightCosts = new FlightCostService();

        public IReadOnlyList<AircraftModel> GetModelsOnSale()
        {
            return GameData.Instance.AircraftModels.Where(IsOnSale).ToList();
        }

        public IReadOnlyList<Airliner> GetFleet(Airline airline)
        {
            return GameData.Instance.Airliners.Where(a => a.Owner == airline).ToList();
        }

        public IReadOnlyList<Airliner> GetAssignable(Route route)
        {
            return GetFleet(route.Owner).Where(a => _routeService.CheckAssign(route, a) == null).ToList();
        }

        public AirlinerMaintenance GetMaintenance(Airliner airliner)
        {
            return GetMaintenance(airliner.Model, airliner.ProductionDate);
        }

        public AirlinerMaintenance GetMaintenance(AircraftModel model, DateTime productionDate)
        {
            CostEnvironment environment = FlightInputs.GetCostEnvironment(GameState.Instance.CurrentDate);

            return new AirlinerMaintenance(
                _flightCosts.GetAgeFactor(productionDate, environment.Date, environment.Rates),
                _flightCosts.GetProductionFactor(model, environment.Date, environment.Rates),
                _flightCosts.GetMaintenanceCost(model, productionDate, 1.0, environment));
        }

        public double GetWeeklyUtilisation(Airliner airliner)
        {
            double occupied = GameData.Instance.Routes
                .SelectMany(r => r.ScheduledFlights)
                .Where(s => s.AssignedAirliner == airliner)
                .Sum(s => s.OccupiedDuration.TotalMinutes);

            // An old save can hold a double booking (known bug #44), which would add up past a full week.
            return Math.Min(1.0, occupied / _minutesPerWeek);
        }

        public string CheckPurchase(Airline buyer, IReadOnlyList<(AircraftModel Model, int Count)> order)
        {
            if (buyer == null)
                return "An order needs an airline to buy it.";

            if (order == null || order.Count == 0)
                return "The order is empty.";

            foreach ((AircraftModel model, int count) in order)
            {
                if (model == null || count <= 0)
                    return "Every line of an order needs an aircraft and an amount of at least one.";

                if (!IsOnSale(model))
                    return $"The {model.Name} is not on sale.";
            }

            // Without one the airliners cannot be registered (Registration throws).
            if (!GameData.Instance.RegistrationTemplates.Any(t => t.Country == buyer.Country))
                return $"Aircraft cannot be registered in {buyer.Country?.Name}.";

            Price total = GetTotal(order);

            if (!buyer.SufficientCash(total))
            {
                Price missing = total - buyer.CashBalance;
                return $"Not enough cash: {missing.Currency.FormatWhole(missing.Amount)} short.";
            }

            return null;
        }

        public OperationResult<IReadOnlyList<Airliner>> Purchase(Airline buyer, IReadOnlyList<(AircraftModel Model, int Count)> order)
        {
            string problem = CheckPurchase(buyer, order);

            if (problem != null)
                return OperationResult<IReadOnlyList<Airliner>>.Fail(problem);

            // Paid in one go, so the order can never stop halfway.
            buyer.SubtractCash(GetTotal(order));

            List<Airliner> bought = new List<Airliner>();

            foreach ((AircraftModel model, int count) in order)
            {
                for (int i = 0; i < count; i++)
                {
                    // Added one at a time: the next registration number is worked out from GameData.Airliners.
                    Airliner airliner = new Airliner(new Registration(buyer.Country), model, buyer, GameState.Instance.CurrentDate);
                    GameData.Instance.Airliners.Add(airliner);
                    bought.Add(airliner);
                }
            }

            return OperationResult<IReadOnlyList<Airliner>>.Ok(bought);
        }

        // Offered in this period and still being built. Everything bought is delivered new, so a type
        // that is out of production cannot be had, however long its period runs.
        private static bool IsOnSale(AircraftModel model)
        {
            return model.IsActive && GameState.Instance.CurrentDate.Year <= model.ProductionEndYear;
        }

        private static Price GetTotal(IReadOnlyList<(AircraftModel Model, int Count)> order)
        {
            return order.Aggregate(new Price(0), (sum, line) => sum + line.Model.Price * line.Count);
        }
    }
}
