using System.Collections.Generic;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// One line of a <see cref="StatementTable"/>. <see cref="Cells"/> is indexed by the table's
    /// columns (so Cells[0] belongs to Columns[0], summary columns first), and may be shorter than the
    /// column list or empty for Section/Untracked rows.
    /// </summary>
    public class StatementRow
    {
        /// <summary>Identifies the row across refreshes so a folded Parent stays folded. Defaults to <see cref="Label"/>.</summary>
        public string Key { get; set; }

        public string Label { get; set; }

        public StatementRowKind Kind { get; set; }

        /// <summary>A small count shown after the label ("x5" - five airliners of this type). Null = none.</summary>
        public string Count { get; set; }

        /// <summary>A colour square before a Child label (the same class colours the charts use). Null = none.</summary>
        public Brush Swatch { get; set; }

        public IReadOnlyList<StatementCell> Cells { get; set; }

        /// <summary>
        /// Optional values for a tiny trend line next to the label, oldest first. Null or fewer than
        /// two values = no trend line.
        /// </summary>
        public IReadOnlyList<double> Trend { get; set; }
    }
}
