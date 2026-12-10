using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Services;
using AeroDynasty.Core.Utilities;
using AeroDynasty.ViewModels.Shared;
using AeroDynasty.WPF.Views.Shared;

namespace AeroDynasty.ViewModels.Airliners
{
    /// <summary>How a cabin is shown on screen, the same on every screen that shows one.</summary>
    public static class CabinPresentation
    {
        public static Brush ClassBrush(CabinClass cabinClass)
        {
            return Application.Current.TryFindResource($"Cabin{cabinClass}Brush") as Brush ?? Brushes.Gray;
        }

        /// <summary>The cabin for a CabinMap, front of the aircraft first.</summary>
        public static IReadOnlyList<CabinMapSection> Sections(AircraftModel model, CabinLayout layout)
        {
            ICabinService cabins = new CabinService();

            return CabinClassInfo.ConfigOrder
                .Where(c => layout.GetSeats(c) > 0)
                .Select(c => new CabinMapSection
                {
                    Label = CabinClassInfo.Label(c),
                    Seats = layout.GetSeats(c),
                    Abreast = cabins.GetAbreast(model, c, layout.GetFit(c)),
                    RowLength = GameData.Instance.CabinCatalog.GetSeatType(c, layout.GetFit(c).SeatTypeId).RowLength,
                    Fill = ClassBrush(c)
                })
                .ToList();
        }

        /// <summary>Seats per class, highest first: "F4 Y24".</summary>
        public static string ClassCounts(CabinLayout layout)
        {
            return string.Join(" ", CabinClassInfo.ConfigOrder
                .Where(c => layout.GetSeats(c) > 0)
                .Select(c => CabinClassInfo.Code(c) + layout.GetSeats(c)));
        }
    }
}
