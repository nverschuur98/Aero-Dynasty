using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace AeroDynasty.ViewModels.Shared
{
    /// <summary>
    /// Looks up the app's palette (AeroDynasty.WPF/Colors.xaml) from a ViewModel, for the places a
    /// ViewModel has to hand a brush to a control (timetable blocks, chart/bar segments). Same job as
    /// RouteViewModel's private GetBrush, shared so new code doesn't need its own copy.
    ///
    /// Brushes are cached and frozen: the same key gives the same instance every time, so a ViewModel
    /// that re-sets a brush property on every refresh doesn't make WPF think something changed.
    /// </summary>
    public static class ThemeBrushes
    {
        private static readonly Dictionary<string, Brush> _cache = new Dictionary<string, Brush>();

        /// <summary>A brush or colour resource by key, as a brush. Resource keys that are Colors become SolidColorBrushes.</summary>
        public static Brush Get(string resourceKey)
        {
            if (_cache.TryGetValue(resourceKey, out Brush cached))
                return cached;

            object resource = Application.Current.Resources[resourceKey];
            Brush brush;

            if (resource is Color color)
                brush = Freeze(new SolidColorBrush(color));
            else
                brush = (Brush)resource;

            _cache[resourceKey] = brush;
            return brush;
        }

        /// <summary>The same palette colour at a given opacity (0 to 1), e.g. a faint wash of the accent.</summary>
        public static Brush Get(string resourceKey, double opacity)
        {
            string cacheKey = resourceKey + "@" + opacity;

            if (_cache.TryGetValue(cacheKey, out Brush cached))
                return cached;

            Color color = Colors.Gray;
            object resource = Application.Current.Resources[resourceKey];

            if (resource is Color c)
                color = c;
            else if (resource is SolidColorBrush solid)
                color = solid.Color;

            color.A = (byte)System.Math.Max(0, System.Math.Min(255, color.A * opacity));

            Brush brush = Freeze(new SolidColorBrush(color));
            _cache[cacheKey] = brush;
            return brush;
        }

        private static Brush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
