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

        // Delivery time by maximum take-off weight (kg)
        private const int _lightWeight = 15000;
        private const int _mediumWeight = 40000;
        private const int _lightMonths = 3;
        private const int _mediumMonths = 6;
        private const int _heavyMonths = 9;

        private readonly IRouteService _routeService = new RouteService();
        private readonly IFlightCostService _flightCosts = new FlightCostService();
        private readonly ICabinService _cabins = new CabinService();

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

        public string CheckPurchase(Airline buyer, IReadOnlyList<AircraftOrderLine> order)
        {
            if (buyer == null)
                return "An order needs an airline to buy it.";

            if (order == null || order.Count == 0)
                return "The order is empty.";

            foreach (AircraftOrderLine line in order)
            {
                if (line?.Model == null || line.Amount <= 0)
                    return "Every line of an order needs an aircraft and an amount of at least one.";

                // Used airliners are the used market's to sell
                if (line.IsUsed)
                    return $"The {line.Model.Name} {line.Listing.SellerRegistration} is a used airliner, not a new one.";

                if (!IsOnSale(line.Model))
                    return $"The {line.Model.Name} is not on sale.";

                string cabinProblem = line.CanConfigure ? _cabins.CheckLayout(buyer, line.Model, line.Cabin) : null;

                if (cabinProblem != null)
                    return $"{line.Model.Name}: {cabinProblem}";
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

        /// <summary>When an aircraft of this type ordered today is delivered: the heavier, the longer.</summary>
        public static DateTime GetDeliveryDate(AircraftModel model)
        {
            int months = model.MaximumTakeoffWeight < _lightWeight ? _lightMonths
                : model.MaximumTakeoffWeight < _mediumWeight ? _mediumMonths
                : _heavyMonths;

            return GameState.Instance.CurrentDate.AddMonths(months);
        }

        public OperationResult<IReadOnlyList<AircraftOnOrder>> Purchase(Airline buyer, IReadOnlyList<AircraftOrderLine> order)
        {
            string problem = CheckPurchase(buyer, order);

            if (problem != null)
                return OperationResult<IReadOnlyList<AircraftOnOrder>>.Fail(problem);

            // Paid in one go, so the order can never stop halfway.
            buyer.SubtractCash(GetTotal(order));

            List<AircraftOnOrder> ordered = new List<AircraftOnOrder>();

            foreach (AircraftOrderLine line in order)
            {
                for (int i = 0; i < line.Amount; i++)
                    ordered.Add(new AircraftOnOrder(line.Model, line.Cabin, GameState.Instance.CurrentDate, GetDeliveryDate(line.Model)));
            }

            buyer.OnOrder.AddRange(ordered);

            return OperationResult<IReadOnlyList<AircraftOnOrder>>.Ok(ordered);
        }

        public void DeliverDue()
        {
            DateTime today = GameState.Instance.CurrentDate;

            foreach (Airline airline in GameData.Instance.Airlines)
            {
                foreach (AircraftOnOrder order in airline.OnOrder.Where(o => o.DeliveryDate <= today).ToList())
                {
                    // Added one at a time: the next registration number is worked out from GameData.Airliners.
                    Airliner airliner = new Airliner(new Registration(airline.Country), order.Model, airline, today);
                    airliner.ApplyLayout(order.Cabin);

                    // Off the order list first, so whoever hears of the new airliner sees it only once
                    airline.OnOrder.Remove(order);
                    GameData.Instance.Airliners.Add(airliner);
                }
            }
        }

        // Offered in this period and still being built. Everything bought is delivered new, so a type
        // that is out of production cannot be had, however long its period runs.
        private static bool IsOnSale(AircraftModel model)
        {
            return model.IsActive && GameState.Instance.CurrentDate.Year <= model.ProductionEndYear;
        }

        // Aircraft and cabin fit-out together
        private static Price GetTotal(IReadOnlyList<AircraftOrderLine> order)
        {
            return order.Aggregate(new Price(0), (sum, line) => sum + line.TotalPrice);
        }
    }
}
