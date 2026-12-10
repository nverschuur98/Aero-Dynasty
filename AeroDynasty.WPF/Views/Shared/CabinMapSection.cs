using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>One cabin on a <see cref="CabinMap"/>: its seats, how they sit and what colour they are.</summary>
    public class CabinMapSection
    {
        public string Label { get; set; }
        public int Seats { get; set; }

        /// <summary>Seats side by side.</summary>
        public int Abreast { get; set; }

        /// <summary>Cabin length one row takes, in the same unit as CabinMap.CabinLength.</summary>
        public double RowLength { get; set; }

        public Brush Fill { get; set; }
    }
}
