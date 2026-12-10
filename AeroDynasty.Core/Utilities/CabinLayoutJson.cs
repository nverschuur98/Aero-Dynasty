using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.CabinModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// A cabin in the savegame, as the "Seats" and "Cabin" properties of whatever holds it (an airliner,
    /// a saved configuration).
    /// </summary>
    internal static class CabinLayoutJson
    {
        private static readonly CabinClass[] _classes = (CabinClass[])Enum.GetValues(typeof(CabinClass));

        public static void Write(Utf8JsonWriter writer, CabinLayout layout)
        {
            // [Economy, PremiumEconomy, Business, First]
            writer.WriteStartArray("Seats");
            foreach (CabinClass cabinClass in _classes)
                writer.WriteNumberValue(layout.GetSeats(cabinClass));
            writer.WriteEndArray();

            // Only the classes that differ from standard seats without options
            writer.WriteStartArray("Cabin");
            foreach (CabinClass cabinClass in _classes)
            {
                CabinClassFit fit = layout.GetFit(cabinClass);
                if (fit.IsStandard)
                    continue;

                writer.WriteStartObject();
                writer.WriteString("Class", cabinClass.ToString());
                if (fit.SeatTypeId != null) writer.WriteString("SeatType", fit.SeatTypeId);
                if (fit.TrayId != null) writer.WriteString("Tray", fit.TrayId);
                if (fit.ScreenId != null) writer.WriteString("Screen", fit.ScreenId);
                if (fit.LightId != null) writer.WriteString("Light", fit.LightId);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }

        /// <summary>
        /// What either property does not say is taken from <paramref name="fallback"/>: saves from before
        /// cabins could be fitted have no "Cabin".
        /// </summary>
        public static CabinLayout Read(JsonElement element, CabinLayout fallback)
        {
            bool hasSeats = element.TryGetProperty("Seats", out JsonElement seats);
            Dictionary<CabinClass, CabinClassFit> fits = _classes.ToDictionary(c => c, c => fallback.GetFit(c));

            if (element.TryGetProperty("Cabin", out JsonElement cabin))
            {
                string Id(JsonElement fit, string name) =>
                    fit.TryGetProperty(name, out JsonElement id) ? id.GetString() : null;

                foreach (JsonElement fit in cabin.EnumerateArray())
                {
                    CabinClass cabinClass = (CabinClass)Enum.Parse(typeof(CabinClass), fit.GetProperty("Class").GetString());
                    fits[cabinClass] = new CabinClassFit(Id(fit, "SeatType"), Id(fit, "Tray"), Id(fit, "Screen"), Id(fit, "Light"));
                }
            }

            return new CabinLayout(
                c => hasSeats ? seats[Array.IndexOf(_classes, c)].GetInt32() : fallback.GetSeats(c),
                c => fits[c]);
        }
    }
}
