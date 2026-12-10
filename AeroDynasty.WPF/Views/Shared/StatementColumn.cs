namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// One column of a <see cref="StatementTable"/>. Summary columns are pinned next to the labels and
    /// Period columns scroll; within each group the table keeps the order of the column list. A row's
    /// Cells[i] belongs to the i-th column of the whole list, whichever group it is in.
    /// </summary>
    public class StatementColumn
    {
        /// <summary>The column title ("YTD", "This month", "Aug", "1947"). Shown upper-cased.</summary>
        public string Header { get; set; }

        /// <summary>A second, dimmer line under the title (a year, "day 14 of 30"). Null/empty = blank line.</summary>
        public string SubHeader { get; set; }

        public StatementColumnKind Kind { get; set; }

        /// <summary>The period is still running (This month, the current year): a small coral square marks it.</summary>
        public bool IsOpen { get; set; }

        /// <summary>0 to 100 draws a thin progress bar under the title (how much of the period has passed). NaN = none.</summary>
        public double Progress { get; set; } = double.NaN;

        /// <summary>Draws a hairline on this column's trailing edge (between a summary block and the periods, or at a year change).</summary>
        public bool HasDivider { get; set; }
    }
}
