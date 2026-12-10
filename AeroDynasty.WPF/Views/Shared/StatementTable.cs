using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AeroDynasty.WPF.Views.Behaviors;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// The app's one statement table: an income statement, a route's passenger figures, a yearly report -
    /// any grid of "lines x periods". It replaces the DataGrid + copy-pasted column builder both the
    /// Finance page and the route page used to carry. Design: the finance table sketch (canvas "Finance
    /// Table Redesign", 2026-12-09).
    ///
    /// What it draws, from <see cref="Columns"/> and <see cref="Rows"/> (the consumer formats every value):
    ///  - a fixed label column that is sized by its content, so a label can never clip;
    ///  - Summary columns (YTD, This month, All time) on a faint band next to the labels;
    ///  - Period columns (months, years), a hairline at year changes. Wider than the page? The hosting page
    ///    scrolls horizontally (this control has no scroller of its own), so there are no pinned columns;
    ///  - row kinds with hierarchy (Section, Parent with folding Child rows, Subtotal, Total, Ratio, Untracked);
    ///  - an open period's header carries a progress bar, so a half-empty column reads as "in progress".
    ///
    /// How it is built: two Grids side by side that share one set of fixed row heights - the left grid
    /// (labels + summary columns) and the right grid (period columns) - so rows line up without any
    /// measure-then-sync step. Everything is created in code (as Wizard and WeekTimetable do) because the
    /// number of columns and rows is data. Reassigning <see cref="Rows"/>/<see cref="Columns"/> rebuilds
    /// the grids but keeps the scroll position (the same Grid instances stay in the ScrollViewer) and which
    /// Parent rows are folded (remembered by row key); a rebuild is skipped when nothing displayed changed.
    /// The control holds no business logic: it never formats money or touches Core.
    /// </summary>
    public class StatementTable : UserControl
    {
        private const string TrendCaption = "12-month trend";

        public static readonly DependencyProperty ColumnsProperty =
            DependencyProperty.Register(nameof(Columns), typeof(IEnumerable<StatementColumn>), typeof(StatementTable),
                new PropertyMetadata(null, OnDataChanged));

        public static readonly DependencyProperty RowsProperty =
            DependencyProperty.Register(nameof(Rows), typeof(IEnumerable<StatementRow>), typeof(StatementTable),
                new PropertyMetadata(null, OnDataChanged));

        /// <summary>Tighter rows and narrower columns (the route page); false is the roomy Finance-page density.</summary>
        public static readonly DependencyProperty IsCompactProperty =
            DependencyProperty.Register(nameof(IsCompact), typeof(bool), typeof(StatementTable),
                new PropertyMetadata(false, OnDataChanged));

        public IEnumerable<StatementColumn> Columns
        {
            get => (IEnumerable<StatementColumn>)GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
        }

        public IEnumerable<StatementRow> Rows
        {
            get => (IEnumerable<StatementRow>)GetValue(RowsProperty);
            set => SetValue(RowsProperty, value);
        }

        public bool IsCompact
        {
            get => (bool)GetValue(IsCompactProperty);
            set => SetValue(IsCompactProperty, value);
        }

        /// <summary>Everything the table remembers about one displayed row so folding and hover can reach it.</summary>
        private sealed class RowVisual
        {
            public StatementRow Row;
            public string Key;
            public string ParentKey;          // set on Child rows: the Parent they fold under
            public bool HasChildren;
            public double Height;
            public RowDefinition LeftDef;
            public RowDefinition RightDef;
            public Border LeftBackground;
            public Border RightBackground;
            public Brush BaseBackground;
            public bool IsHidden;
            public TextBlock Chevron;
            public readonly List<UIElement> Elements = new List<UIElement>();
        }

        private readonly Grid _pinned;
        private readonly Grid _scrolling;
        private readonly List<RowVisual> _visuals = new List<RowVisual>();
        private readonly HashSet<string> _collapsed = new HashSet<string>();
        private string _signature;
        private int _hoverRow = -1;
        private double _headerHeight;

        // Resolved from the app's resource dictionaries on every rebuild (cheap), with fallbacks that match Colors.xaml.
        private Brush _text, _accent, _income, _expense, _wash, _band, _subtotalBg, _totalBg;
        private Brush _hair, _headerHair, _headerBg, _rule, _divider, _track, _barFill;

        public StatementTable()
        {
            _pinned = new Grid { Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top };
            _scrolling = new Grid { Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top };

            // No ScrollViewer in here: when the columns are wider than the page, the PAGE hosting the table
            // scrolls (wrap it in a horizontal ScrollViewer, see FinanceView). The table just reports its
            // natural width - labels + summary columns + every period column at its minimum width.
            Grid root = new Grid { VerticalAlignment = VerticalAlignment.Top };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_scrolling, 1);
            root.Children.Add(_pinned);
            root.Children.Add(_scrolling);
            Content = root;

            // Hover is tracked by position over both panels (a row's cells are siblings, not children, of its
            // background, so the background itself never sees the pointer).
            _pinned.MouseMove += Panel_MouseMove;
            _scrolling.MouseMove += Panel_MouseMove;
            _pinned.MouseLeave += Panel_MouseLeave;
            _scrolling.MouseLeave += Panel_MouseLeave;
        }

        private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as StatementTable)?.Rebuild();
        }

        // ---- Sizes (roomy vs compact) ----

        private double LabelMinWidth => IsCompact ? 170 : 200;
        private double SummaryWidth => IsCompact ? 92 : 110;
        private double PeriodWidth => IsCompact ? 80 : 95;
        private double CellPadding => IsCompact ? 10 : 12;
        private double HeaderHeight => IsCompact ? 48 : 56;

        private double HeightOf(StatementRowKind kind)
        {
            bool c = IsCompact;
            switch (kind)
            {
                case StatementRowKind.Section: return c ? 30 : 34;
                case StatementRowKind.Parent: return c ? 28 : 32;
                case StatementRowKind.Child: return c ? 24 : 28;
                case StatementRowKind.Subtotal: return c ? 34 : 38;
                case StatementRowKind.Total: return c ? 36 : 44;
                case StatementRowKind.Ratio: return c ? 28 : 30;
                case StatementRowKind.Untracked: return c ? 24 : 28;
                default: return c ? 28 : 32;
            }
        }

        /// <summary>Font size, weight and opacity of a row's label and values, by kind.</summary>
        private void LookOf(StatementRowKind kind, out double size, out FontWeight weight, out double opacity)
        {
            double shrink = IsCompact ? 0.5 : 0;

            switch (kind)
            {
                case StatementRowKind.Section: size = 10.5; weight = FontWeights.SemiBold; opacity = 0.7; return;
                case StatementRowKind.Parent: size = 12 - shrink; weight = FontWeights.SemiBold; opacity = 1; return;
                case StatementRowKind.Child: size = 11.5 - shrink; weight = FontWeights.Normal; opacity = 0.85; return;
                case StatementRowKind.Subtotal: size = 12 - shrink; weight = FontWeights.Bold; opacity = 1; return;
                case StatementRowKind.Total: size = 13 - shrink; weight = FontWeights.Bold; opacity = 1; return;
                case StatementRowKind.Ratio: size = 11; weight = FontWeights.Normal; opacity = 0.7; return;
                case StatementRowKind.Untracked: size = 11; weight = FontWeights.Normal; opacity = 0.5; return;
                default: size = 12 - shrink; weight = FontWeights.Normal; opacity = 1; return;
            }
        }

        // ---- Building ----

        private void Rebuild()
        {
            List<StatementColumn> columns = Columns == null ? new List<StatementColumn>() : Columns.ToList();
            List<StatementRow> rows = Rows == null ? new List<StatementRow>() : Rows.ToList();

            // The simulation re-assigns both lists every tick; most ticks change nothing on screen.
            string signature = BuildSignature(columns, rows);
            if (signature == _signature)
                return;
            _signature = signature;

            ResolveBrushes();

            _pinned.Children.Clear();
            _pinned.RowDefinitions.Clear();
            _pinned.ColumnDefinitions.Clear();
            _scrolling.Children.Clear();
            _scrolling.RowDefinitions.Clear();
            _scrolling.ColumnDefinitions.Clear();
            _visuals.Clear();
            _hoverRow = -1;
            _headerHeight = HeaderHeight;

            // Table column index -> index of its column inside its own grid.
            Dictionary<int, int> gridColumn = new Dictionary<int, int>();

            _pinned.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = LabelMinWidth, MaxWidth = 340 });
            int pinnedColumns = 1;
            int periodColumns = 0;

            for (int i = 0; i < columns.Count; i++)
            {
                if (columns[i].Kind == StatementColumnKind.Summary)
                {
                    _pinned.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SummaryWidth) });
                    gridColumn[i] = pinnedColumns++;
                }
                else
                {
                    _scrolling.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = PeriodWidth });
                    gridColumn[i] = periodColumns++;
                }
            }

            // A scroll area with no period columns would have no columns at all.
            if (periodColumns == 0)
                _scrolling.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });

            int rowCount = rows.Count + 1; // + header
            _pinned.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_headerHeight) });
            _scrolling.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_headerHeight) });
            foreach (StatementRow row in rows)
            {
                _pinned.RowDefinitions.Add(new RowDefinition { Height = new GridLength(HeightOf(row.Kind)) });
                _scrolling.RowDefinitions.Add(new RowDefinition { Height = new GridLength(HeightOf(row.Kind)) });
            }

            // Column bands and dividers go in first so everything else draws over them.
            for (int i = 0; i < columns.Count; i++)
            {
                Grid grid = columns[i].Kind == StatementColumnKind.Summary ? _pinned : _scrolling;

                if (columns[i].Kind == StatementColumnKind.Summary)
                    AddSpanning(grid, new Border { Background = _band }, gridColumn[i], rowCount);

                if (columns[i].HasDivider)
                    AddSpanning(grid, new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Right, Background = _divider }, gridColumn[i], rowCount);
            }

            BuildHeader(columns, gridColumn, rows.Any(r => r.Trend != null && r.Trend.Count >= 2) && !IsCompact);

            string lastParentKey = null;
            for (int r = 0; r < rows.Count; r++)
            {
                StatementRow row = rows[r];
                RowVisual v = new RowVisual
                {
                    Row = row,
                    Key = row.Key ?? row.Label ?? string.Empty,
                    Height = HeightOf(row.Kind),
                    LeftDef = _pinned.RowDefinitions[r + 1],
                    RightDef = _scrolling.RowDefinitions[r + 1]
                };

                if (row.Kind == StatementRowKind.Child)
                    v.ParentKey = lastParentKey;
                else
                    lastParentKey = row.Kind == StatementRowKind.Parent ? v.Key : null;

                v.HasChildren = row.Kind == StatementRowKind.Parent
                    && r + 1 < rows.Count
                    && rows[r + 1].Kind == StatementRowKind.Child;

                v.BaseBackground = row.Kind == StatementRowKind.Subtotal ? _subtotalBg
                    : row.Kind == StatementRowKind.Total ? _totalBg
                    : Brushes.Transparent;

                BuildRowBackgrounds(v, r + 1, pinnedColumns, Math.Max(1, _scrolling.ColumnDefinitions.Count));
                BuildLabel(v, r + 1);

                for (int c = 0; c < columns.Count; c++)
                {
                    if (row.Cells == null || c >= row.Cells.Count || row.Cells[c] == null)
                        continue;
                    if (row.Kind == StatementRowKind.Section || row.Kind == StatementRowKind.Untracked)
                        continue;

                    bool isPinnedColumn = columns[c].Kind == StatementColumnKind.Summary;
                    FrameworkElement cell = BuildCell(row, row.Cells[c]);
                    Grid.SetRow(cell, r + 1);
                    Grid.SetColumn(cell, gridColumn[c]);
                    (isPinnedColumn ? _pinned : _scrolling).Children.Add(cell);
                    v.Elements.Add(cell);
                }

                _visuals.Add(v);
            }

            ApplyFolding();
        }

        private void BuildHeader(List<StatementColumn> columns, Dictionary<int, int> gridColumn, bool showTrendCaption)
        {
            // One hairline under the header row on each side (a row separator, deliberately not a band or a coral line).
            // The header row has its own muted background (TableHeaderBrush, the app's base slate) so it is
            // clearly set apart from the figures below it.
            AddBorderRow(_pinned, 0, _pinned.ColumnDefinitions.Count, _headerBg, _headerHair);
            AddBorderRow(_scrolling, 0, Math.Max(1, _scrolling.ColumnDefinitions.Count), _headerBg, _headerHair);

            if (showTrendCaption)
            {
                TextBlock caption = MakeText(TrendCaption.ToUpper(CultureInfo.CurrentCulture), 10.5, FontWeights.SemiBold, 0.7);
                caption.HorizontalAlignment = HorizontalAlignment.Right;
                caption.VerticalAlignment = VerticalAlignment.Center;
                caption.Margin = new Thickness(0, 0, 14, 0);
                Grid.SetRow(caption, 0);
                Grid.SetColumn(caption, 0);
                _pinned.Children.Add(caption);
            }

            for (int c = 0; c < columns.Count; c++)
            {
                FrameworkElement header = BuildColumnHeader(columns[c]);
                Grid.SetRow(header, 0);
                Grid.SetColumn(header, gridColumn[c]);
                (columns[c].Kind == StatementColumnKind.Summary ? _pinned : _scrolling).Children.Add(header);
            }
        }

        private FrameworkElement BuildColumnHeader(StatementColumn column)
        {
            StackPanel panel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(CellPadding, 0, CellPadding, 0)
            };

            StackPanel title = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (column.IsOpen)
            {
                title.Children.Add(new Rectangle
                {
                    Width = 6,
                    Height = 6,
                    Fill = _accent,
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            title.Children.Add(MakeText((column.Header ?? string.Empty).ToUpper(CultureInfo.CurrentCulture), 10.5, FontWeights.SemiBold, 0.7));
            panel.Children.Add(title);

            if (!double.IsNaN(column.Progress) && !double.IsInfinity(column.Progress))
            {
                double percent = Math.Max(0, Math.Min(100, column.Progress));
                Grid bar = new Grid { Height = 3, Margin = new Thickness(0, 5, 0, 0) };
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(percent, GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - percent, GridUnitType.Star) });
                bar.Children.Add(new Border { Background = _track });
                Border filled = new Border { Background = _accent };
                bar.Children.Add(filled);
                Grid.SetColumn(bar.Children[0], 0);
                Grid.SetColumnSpan(bar.Children[0], 2);
                Grid.SetColumn(filled, 0);
                panel.Children.Add(bar);
            }

            TextBlock sub = MakeText(column.SubHeader ?? string.Empty, 9.5, FontWeights.Normal, 0.4);
            sub.HorizontalAlignment = HorizontalAlignment.Right;
            sub.Margin = new Thickness(0, 4, 0, 0);
            sub.MinHeight = 11;
            panel.Children.Add(sub);

            return panel;
        }

        private void BuildRowBackgrounds(RowVisual v, int gridRow, int pinnedColumns, int scrollingColumns)
        {
            bool hairline = v.Row.Kind != StatementRowKind.Section;
            Brush hair = hairline ? _hair : Brushes.Transparent;

            v.LeftBackground = AddBorderRow(_pinned, gridRow, pinnedColumns, v.BaseBackground, hair);
            v.RightBackground = AddBorderRow(_scrolling, gridRow, scrollingColumns, v.BaseBackground, hair);
            v.Elements.Add(v.LeftBackground);
            v.Elements.Add(v.RightBackground);

            // A subtotal/total carries a one-pixel rule above it, the same weight as a form field's outline.
            if (v.Row.Kind == StatementRowKind.Subtotal || v.Row.Kind == StatementRowKind.Total)
            {
                v.Elements.Add(AddRule(_pinned, gridRow, pinnedColumns));
                v.Elements.Add(AddRule(_scrolling, gridRow, scrollingColumns));
            }
        }

        private Border AddBorderRow(Grid grid, int gridRow, int columnSpan, Brush background, Brush bottomHairline)
        {
            Border border = new Border
            {
                Background = background,
                BorderBrush = bottomHairline,
                BorderThickness = new Thickness(0, 0, 0, 1),
                IsHitTestVisible = false
            };
            Grid.SetRow(border, gridRow);
            Grid.SetColumn(border, 0);
            Grid.SetColumnSpan(border, columnSpan);
            grid.Children.Add(border);
            return border;
        }

        private Rectangle AddRule(Grid grid, int gridRow, int columnSpan)
        {
            Rectangle rule = new Rectangle { Height = 1, Fill = _rule, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
            Grid.SetRow(rule, gridRow);
            Grid.SetColumn(rule, 0);
            Grid.SetColumnSpan(rule, columnSpan);
            grid.Children.Add(rule);
            return rule;
        }

        private static void AddSpanning(Grid grid, FrameworkElement element, int column, int rowSpan)
        {
            element.IsHitTestVisible = false;
            Grid.SetRow(element, 0);
            Grid.SetRowSpan(element, rowSpan);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }

        private void BuildLabel(RowVisual v, int gridRow)
        {
            StatementRow row = v.Row;
            double size;
            FontWeight weight;
            double opacity;
            LookOf(row.Kind, out size, out weight, out opacity);

            Grid label = new Grid { Background = Brushes.Transparent };
            label.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            label.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // The text sits after a left gutter (17) that holds the fold chevron; Child rows are indented further (40).
            double indent = row.Kind == StatementRowKind.Child ? 40 : 17;
            string text = row.Label ?? string.Empty;
            if (row.Kind == StatementRowKind.Section)
                text = text.ToUpper(CultureInfo.CurrentCulture);

            StackPanel line = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(indent, 0, 8, row.Kind == StatementRowKind.Section ? 8 : 0),
                VerticalAlignment = row.Kind == StatementRowKind.Section ? VerticalAlignment.Bottom : VerticalAlignment.Center
            };

            TextBlock name = MakeText(text, size, weight, opacity);
            line.Children.Add(name);

            if (!string.IsNullOrEmpty(row.Count))
            {
                TextBlock count = MakeText(row.Count, 10.5, FontWeights.SemiBold, 0.55);
                count.Margin = new Thickness(8, 0, 0, 0);
                line.Children.Add(count);
            }

            Grid.SetColumnSpan(line, 1);
            label.Children.Add(line);

            if (row.Kind == StatementRowKind.Parent && v.HasChildren)
            {
                TextBlock chevron = MakeText("▾", 9, FontWeights.Normal, 0.55);
                chevron.Margin = new Thickness(2, 0, 0, 0);
                chevron.HorizontalAlignment = HorizontalAlignment.Left;
                chevron.VerticalAlignment = VerticalAlignment.Center;
                chevron.IsHitTestVisible = false;
                Grid.SetColumnSpan(chevron, 2);
                label.Children.Add(chevron);
                v.Chevron = chevron;

                label.Cursor = Cursors.Hand;
                string key = v.Key;
                label.MouseLeftButtonUp += (s, e) => ToggleParent(key);
            }

            if (row.Kind == StatementRowKind.Child && row.Swatch != null)
            {
                Rectangle swatch = new Rectangle
                {
                    Width = 8,
                    Height = 8,
                    Fill = row.Swatch,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(23, 0, 0, 0),
                    IsHitTestVisible = false
                };
                Grid.SetColumnSpan(swatch, 2);
                label.Children.Add(swatch);
            }

            if (!IsCompact && row.Trend != null && row.Trend.Count >= 2
                && row.Kind != StatementRowKind.Section && row.Kind != StatementRowKind.Untracked)
            {
                bool rising = row.Trend[row.Trend.Count - 1] >= row.Trend[0];
                Sparkline trend = new Sparkline
                {
                    Width = 56,
                    Height = 16,
                    Values = row.Trend.ToList(),
                    Stroke = rising ? _income : _expense,
                    Margin = new Thickness(8, 0, 14, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                Grid.SetColumn(trend, 1);
                label.Children.Add(trend);
            }

            Grid.SetRow(label, gridRow);
            Grid.SetColumn(label, 0);
            _pinned.Children.Add(label);
            v.Elements.Add(label);
        }

        private FrameworkElement BuildCell(StatementRow row, StatementCell cell)
        {
            double size;
            FontWeight weight;
            double opacity;
            LookOf(row.Kind, out size, out weight, out opacity);

            Brush brush;
            switch (cell.Tone)
            {
                case StatementTone.Negative: brush = _expense; break;
                case StatementTone.Positive: brush = _income; break;
                default: brush = _text; break;
            }
            if (cell.Tone == StatementTone.Zero)
                opacity = 0.3;

            TextBlock text = MakeText(cell.Text ?? string.Empty, size, weight, opacity);
            text.Foreground = brush;
            text.HorizontalAlignment = HorizontalAlignment.Right;
            // Same-width digits, so a column of figures lines up (needs a font with tabular figures; harmless otherwise).
            Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);

            FrameworkElement result = text;
            bool hasBar = !double.IsNaN(cell.Bar) && !double.IsInfinity(cell.Bar);

            if (hasBar)
            {
                double percent = Math.Max(0, Math.Min(100, cell.Bar));
                Grid bar = new Grid { Height = 3, Margin = new Thickness(0, 3, 0, 0) };
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(percent, GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - percent, GridUnitType.Star) });
                Border track = new Border { Background = _track };
                Grid.SetColumnSpan(track, 2);
                bar.Children.Add(track);
                bar.Children.Add(new Border { Background = _barFill });

                StackPanel stack = new StackPanel { Background = Brushes.Transparent };
                stack.Children.Add(text);
                stack.Children.Add(bar);
                result = stack;
            }

            result.VerticalAlignment = VerticalAlignment.Center;
            result.Margin = new Thickness(CellPadding, 0, CellPadding, 0);

            if (!string.IsNullOrEmpty(cell.ToolTip))
            {
                // A plain string: the app-wide ToolTip style gives it the standard chrome.
                result.ToolTip = cell.ToolTip;
                if (result is TextBlock)
                    result.SetValue(TextBlock.BackgroundProperty, Brushes.Transparent);
            }

            return result;
        }

        private TextBlock MakeText(string text, double size, FontWeight weight, double opacity)
        {
            return new TextBlock
            {
                Text = text,
                // Set explicitly: without it the text takes whatever foreground the surrounding window hands down (plain white), not the app's off-white.
                Foreground = _text,
                FontFamily = new FontFamily("Montserrat"),
                FontSize = size,
                FontWeight = weight,
                Opacity = opacity,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap
            };
        }

        // ---- Folding ----

        private void ToggleParent(string key)
        {
            if (!_collapsed.Add(key))
                _collapsed.Remove(key);

            ApplyFolding();
        }

        /// <summary>Hides the Child rows of every folded Parent (zero-height rows, collapsed elements) and points each chevron.</summary>
        private void ApplyFolding()
        {
            foreach (RowVisual v in _visuals)
            {
                bool hidden = v.ParentKey != null && _collapsed.Contains(v.ParentKey);
                v.IsHidden = hidden;

                GridLength height = new GridLength(hidden ? 0 : v.Height);
                v.LeftDef.Height = height;
                v.RightDef.Height = height;

                Visibility visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
                foreach (UIElement element in v.Elements)
                    element.Visibility = visibility;

                if (v.Chevron != null)
                    v.Chevron.Text = _collapsed.Contains(v.Key) ? "▸" : "▾";
            }
        }

        // ---- Hover ----

        private void Panel_MouseMove(object sender, MouseEventArgs e)
        {
            Grid panel = sender as Grid;
            if (panel == null)
                return;

            SetHover(RowAt(e.GetPosition(panel).Y));
        }

        private void Panel_MouseLeave(object sender, MouseEventArgs e)
        {
            SetHover(-1);
        }

        private int RowAt(double y)
        {
            double top = _headerHeight;
            if (y < top)
                return -1;

            for (int i = 0; i < _visuals.Count; i++)
            {
                if (_visuals[i].IsHidden)
                    continue;

                top += _visuals[i].Height;
                if (y < top)
                    return i;
            }

            return -1;
        }

        private void SetHover(int index)
        {
            if (index == _hoverRow)
                return;

            if (_hoverRow >= 0 && _hoverRow < _visuals.Count)
                PaintRow(_visuals[_hoverRow], _visuals[_hoverRow].BaseBackground);

            _hoverRow = index;

            if (index >= 0 && index < _visuals.Count)
            {
                StatementRowKind kind = _visuals[index].Row.Kind;
                if (kind != StatementRowKind.Section && kind != StatementRowKind.Untracked)
                    PaintRow(_visuals[index], _wash);
            }
        }

        private static void PaintRow(RowVisual v, Brush brush)
        {
            v.LeftBackground.Background = brush;
            v.RightBackground.Background = brush;
        }

        // ---- Brushes and change detection ----

        private void ResolveBrushes()
        {
            Color text = ResourceColor("LightAccentColor", Color.FromRgb(0xE0, 0xE1, 0xDD));
            Color accent = ResourceColor("AccentColor", Color.FromRgb(0xED, 0x6A, 0x5A));
            Color teal = ResourceColor("SecondaryColor", Color.FromRgb(0x37, 0x84, 0x95));

            _text = Frozen(text);
            _accent = Frozen(accent);
            _income = Frozen(ResourceColor("IncomeColorL20", Color.FromRgb(0x7A, 0xB6, 0x88)));
            _expense = Frozen(ResourceColor("ExpenseColorL30", Color.FromRgb(0xD3, 0x85, 0x85)));
            _wash = Frozen(Color.FromArgb(0x20, teal.R, teal.G, teal.B));
            _band = Frozen(Color.FromArgb(0x12, teal.R, teal.G, teal.B));
            _subtotalBg = Frozen(Color.FromArgb(0x14, teal.R, teal.G, teal.B));
            _totalBg = Frozen(Color.FromArgb(0x24, teal.R, teal.G, teal.B));
            _barFill = Frozen(Color.FromArgb(0xE6, teal.R, teal.G, teal.B));
            _headerBg = Frozen(ResourceColor("PrimaryColor", Color.FromRgb(0x44, 0x40, 0x54))); // = TableHeaderBrush
            _hair = Frozen(Color.FromArgb(0x10, text.R, text.G, text.B));
            _headerHair = Frozen(Color.FromArgb(0x1A, text.R, text.G, text.B));
            _rule = Frozen(Color.FromArgb(0x40, text.R, text.G, text.B));
            _divider = Frozen(Color.FromArgb(0x24, text.R, text.G, text.B));
            _track = Frozen(Color.FromArgb(0x33, text.R, text.G, text.B));
        }

        private static Color ResourceColor(string key, Color fallback)
        {
            if (Application.Current != null && Application.Current.Resources[key] is Color color)
                return color;

            return fallback;
        }

        private static Brush Frozen(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private string BuildSignature(List<StatementColumn> columns, List<StatementRow> rows)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(IsCompact ? 'c' : 'r').Append('#');

            foreach (StatementColumn c in columns)
                sb.Append(c.Header).Append('|').Append(c.SubHeader).Append('|').Append((int)c.Kind).Append('|')
                  .Append(c.IsOpen).Append('|').Append(c.Progress).Append('|').Append(c.HasDivider).Append(';');

            sb.Append('#');

            foreach (StatementRow r in rows)
            {
                sb.Append(r.Key).Append('|').Append(r.Label).Append('|').Append((int)r.Kind).Append('|').Append(r.Count)
                  .Append('|').Append(r.Swatch).Append('|');

                if (r.Cells != null)
                {
                    foreach (StatementCell cell in r.Cells)
                    {
                        if (cell == null)
                            sb.Append("~,");
                        else
                            sb.Append(cell.Text).Append('^').Append((int)cell.Tone).Append('^').Append(cell.Bar).Append('^').Append(cell.ToolTip).Append(',');
                    }
                }

                sb.Append('|');
                if (r.Trend != null)
                    foreach (double t in r.Trend)
                        sb.Append(t).Append(',');

                sb.Append(';');
            }

            return sb.ToString();
        }
    }
}
