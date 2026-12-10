using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>The one implementation of <see cref="ICabinService"/>. Stateless: it works on GameData.</summary>
    public class CabinService : ICabinService
    {
        private static CabinCatalog Catalog => GameData.Instance.CabinCatalog;

        public IReadOnlyList<SeatType> GetSeatTypes(Airline airline, CabinClass cabinClass)
        {
            return Catalog.SeatTypes
                .Where(s => s.CabinClass == cabinClass && IsAvailable(airline, s.FromYear, s.TechnologyId))
                .ToList();
        }

        public IReadOnlyList<CabinOption> GetOptions(Airline airline, CabinOptionCategory category)
        {
            return Catalog.Options
                .Where(o => o.Category == category && IsAvailable(airline, o.FromYear, o.TechnologyId))
                .ToList();
        }

        public int GetAbreast(AircraftModel model, CabinClass cabinClass, CabinClassFit fit)
        {
            return Math.Max(1, model.SeatsAbreast + Catalog.GetSeatType(cabinClass, fit.SeatTypeId).AbreastChange);
        }

        public int GetRows(AircraftModel model, CabinLayout layout, CabinClass cabinClass)
        {
            int abreast = GetAbreast(model, cabinClass, layout.GetFit(cabinClass));

            return (layout.GetSeats(cabinClass) + abreast - 1) / abreast;
        }

        public int GetLengthUsed(AircraftModel model, CabinLayout layout)
        {
            return Classes().Sum(c => GetRows(model, layout, c) * Catalog.GetSeatType(c, layout.GetFit(c).SeatTypeId).RowLength);
        }

        public Price GetSeatExtra(CabinClass cabinClass, CabinClassFit fit)
        {
            Price extra = Catalog.GetSeatType(cabinClass, fit.SeatTypeId).Price;

            foreach (string id in new[] { fit.TrayId, fit.ScreenId, fit.LightId })
            {
                CabinOption option = Catalog.GetOption(id);
                if (option != null)
                    extra += option.Price;
            }

            // CabinData.json is in 1946 money
            return extra * GameData.Instance.GlobalModifiers.InflationIndex;
        }

        public Price GetFitOutCost(CabinLayout layout)
        {
            return Classes().Aggregate(new Price(0),
                (sum, c) => sum + GetSeatExtra(c, layout.GetFit(c)) * layout.GetSeats(c));
        }

        public string CheckLayout(Airline airline, AircraftModel model, CabinLayout layout)
        {
            if (airline == null || model == null || layout == null)
                return "A cabin needs an airline, an aircraft and a layout.";

            if (layout.TotalSeats == 0)
                return model.maxPax > 0 ? "The cabin has no seats." : null;

            if (model.SeatsAbreast == 0)
                return $"The {model.Name} has no passenger cabin.";

            foreach (CabinClass cabinClass in Classes().Where(c => layout.GetSeats(c) > 0))
            {
                if (!airline.UnlockedCabinClasses.Contains(cabinClass))
                    return $"{cabinClass} class has not been researched.";

                CabinClassFit fit = layout.GetFit(cabinClass);

                if (fit.SeatTypeId != null && !GetSeatTypes(airline, cabinClass).Any(s => s.Id == fit.SeatTypeId))
                    return $"The chosen {cabinClass} seat is not available.";

                foreach (string id in new[] { fit.TrayId, fit.ScreenId, fit.LightId })
                {
                    CabinOption option = Catalog.GetOption(id);
                    if (id != null && (option == null || !IsAvailable(airline, option.FromYear, option.TechnologyId)))
                        return $"A chosen {cabinClass} seat option is not available.";
                }
            }

            if (layout.TotalSeats > model.maxPax)
                return $"The {model.Name} may carry at most {model.maxPax} passengers.";

            int over = GetLengthUsed(model, layout) - model.CabinLength;

            return over > 0 ? $"The seats are {over} cm longer than the cabin." : null;
        }

        public IReadOnlyList<SavedCabinConfiguration> GetSavedConfigurations(Airline airline, AircraftModel model)
        {
            return airline.CabinConfigurations.Where(c => c.Model == model).ToList();
        }

        public SavedCabinConfiguration SaveConfiguration(Airline airline, AircraftModel model, string name, CabinLayout layout)
        {
            name = string.IsNullOrWhiteSpace(name)
                ? $"Setup {GetSavedConfigurations(airline, model).Count + 1}"
                : name.Trim();

            SavedCabinConfiguration saved = new SavedCabinConfiguration(model, name, layout);
            int index = airline.CabinConfigurations.FindIndex(c => c.Model == model
                && string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase));

            if (index >= 0)
                airline.CabinConfigurations[index] = saved;
            else
                airline.CabinConfigurations.Add(saved);

            return saved;
        }

        private static bool IsAvailable(Airline airline, int fromYear, string technologyId)
        {
            return GameState.Instance.CurrentDate.Year >= fromYear
                && (technologyId == null || airline.ResearchedTechnologyIDs.Contains(technologyId));
        }

        private static IEnumerable<CabinClass> Classes() => Enum.GetValues(typeof(CabinClass)).Cast<CabinClass>();
    }
}
