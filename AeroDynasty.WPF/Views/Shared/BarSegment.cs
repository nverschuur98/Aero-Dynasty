using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// One segment of a <see cref="SegmentedBar"/>: how big it is relative to the others, what colour it
    /// is, the text drawn inside it and the caption drawn under it. A plain data class, same shape as
    /// TrendSeries/DonutSlice - the consuming ViewModel builds a list of these and hands it over.
    /// </summary>
    public class BarSegment
    {
        /// <summary>Relative size. Only the ratio between segments matters; a zero or negative value is not drawn.</summary>
        public double Value { get; set; }

        public Brush Fill { get; set; }

        /// <summary>Drawn centred inside the segment (e.g. "34%"). Optional.</summary>
        public string Text { get; set; }

        /// <summary>Drawn under the segment's left edge (e.g. "Out 1h 05"). Optional.</summary>
        public string Label { get; set; }

        /// <summary>Colour of <see cref="Text"/>. Null = the app's dark ink colour (readable on every fill used so far).</summary>
        public Brush TextBrush { get; set; }

        public string ToolTipText { get; set; }

        public BarSegment()
        {
        }

        public BarSegment(double value, Brush fill, string text = null, string label = null)
        {
            Value = value;
            Fill = fill;
            Text = text;
            Label = label;
        }
    }
}
