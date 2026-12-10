using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using AeroDynasty.WPF.Views.Form;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// The app's table for rows of things (manufacturers, airports, airliners, routes) - the companion of
    /// <see cref="StatementTable"/>, which is for lines x periods. It looks the same (slate heading row,
    /// hairlines, hover wash) but is built on a virtualized ListView + GridView, so a list of thousands of
    /// rows stays fast.
    ///
    /// Usage: declare the columns as <see cref="RecordColumn"/>s inside RecordTable.Columns, bind
    /// <see cref="ItemsSource"/>, and set <see cref="RowCommand"/> to make a whole row clickable.
    ///
    /// Two layout rules:
    ///  - A long list needs a bounded height (a "*" grid row). Directly inside a vertically scrolling page
    ///    it would be given infinite height and draw every row, losing virtualization.
    ///  - If it can be wider than its card, set <see cref="ScrollsSideways"/> (and use pixel widths, not star
    ///    widths). Never wrap it in a horizontal ScrollViewer: that pushes its vertical scrollbar off screen.
    /// </summary>
    public class RecordTable : UserControl
    {
        private const double MinStarColumnWidth = 160;

        // Room kept free for the vertical scrollbar when sharing out star widths, so the last column is not covered.
        private const double ScrollBarAllowance = 20;

        public static readonly DependencyProperty ItemsSourceProperty =
            DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(RecordTable), new PropertyMetadata(null));

        public static readonly DependencyProperty SelectedItemProperty =
            DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(RecordTable),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        /// <summary>Run with the row's item when a row is clicked anywhere (or Enter is pressed on it).</summary>
        public static readonly DependencyProperty RowCommandProperty =
            DependencyProperty.Register(nameof(RowCommand), typeof(ICommand), typeof(RecordTable), new PropertyMetadata(null));

        /// <summary>Shown in place of rows when there are none.</summary>
        public static readonly DependencyProperty EmptyTextProperty =
            DependencyProperty.Register(nameof(EmptyText), typeof(string), typeof(RecordTable),
                new PropertyMetadata("Nothing to show.", OnEmptyTextChanged));

        /// <summary>Anything to keep under the rows, e.g. a total line.</summary>
        public static readonly DependencyProperty FooterContentProperty =
            DependencyProperty.Register(nameof(FooterContent), typeof(object), typeof(RecordTable), new PropertyMetadata(null));

        /// <summary>
        /// Keys of columns to leave out (a cabin class that is not unlocked yet). Read when the table is
        /// first shown, since the column set is built once.
        /// </summary>
        public static readonly DependencyProperty HiddenColumnsProperty =
            DependencyProperty.Register(nameof(HiddenColumns), typeof(IEnumerable<string>), typeof(RecordTable), new PropertyMetadata(null));

        /// <summary>
        /// Run with a column's <see cref="RecordColumn.SortKey"/> when its heading is clicked. The table
        /// does not sort: the owner of the rows does, and says how it did through <see cref="SortedBy"/>
        /// and <see cref="SortDescending"/>, since only it knows about groups and what a cell really holds.
        /// </summary>
        public static readonly DependencyProperty SortCommandProperty =
            DependencyProperty.Register(nameof(SortCommand), typeof(ICommand), typeof(RecordTable), new PropertyMetadata(null));

        /// <summary>The sort key of the column the rows are sorted by, or null. Marks that heading.</summary>
        public static readonly DependencyProperty SortedByProperty =
            DependencyProperty.Register(nameof(SortedBy), typeof(string), typeof(RecordTable), new PropertyMetadata(null, OnSortChanged));

        public static readonly DependencyProperty SortDescendingProperty =
            DependencyProperty.Register(nameof(SortDescending), typeof(bool), typeof(RecordTable), new PropertyMetadata(false, OnSortChanged));

        public ICommand SortCommand
        {
            get => (ICommand)GetValue(SortCommandProperty);
            set => SetValue(SortCommandProperty, value);
        }

        public string SortedBy
        {
            get => (string)GetValue(SortedByProperty);
            set => SetValue(SortedByProperty, value);
        }

        public bool SortDescending
        {
            get => (bool)GetValue(SortDescendingProperty);
            set => SetValue(SortDescendingProperty, value);
        }

        public IEnumerable<string> HiddenColumns
        {
            get => (IEnumerable<string>)GetValue(HiddenColumnsProperty);
            set => SetValue(HiddenColumnsProperty, value);
        }

        public IEnumerable ItemsSource
        {
            get => (IEnumerable)GetValue(ItemsSourceProperty);
            set => SetValue(ItemsSourceProperty, value);
        }

        public object SelectedItem
        {
            get => GetValue(SelectedItemProperty);
            set => SetValue(SelectedItemProperty, value);
        }

        public ICommand RowCommand
        {
            get => (ICommand)GetValue(RowCommandProperty);
            set => SetValue(RowCommandProperty, value);
        }

        public string EmptyText
        {
            get => (string)GetValue(EmptyTextProperty);
            set => SetValue(EmptyTextProperty, value);
        }

        public object FooterContent
        {
            get => GetValue(FooterContentProperty);
            set => SetValue(FooterContentProperty, value);
        }

        /// <summary>The columns, left to right. Filled from XAML.</summary>
        public List<RecordColumn> Columns { get; } = new List<RecordColumn>();

        /// <summary>
        /// Property name on a row item that holds the Brush of its left edge (a status, "this one is
        /// yours"). A null brush draws no edge. Set once, in XAML.
        /// </summary>
        public string RowEdgeBrushPath { get; set; }

        /// <summary>
        /// Property name on a row item that holds a bool: true draws the row dimmed (not available, already
        /// taken). It stays clickable. Set once, in XAML.
        /// </summary>
        public string RowDimPath { get; set; }

        /// <summary>
        /// Property name on a row item that holds a bool: true marks a group's heading row, drawn on a
        /// faint light background (hover and selection still show over it). Set once, in XAML.
        /// </summary>
        public string RowGroupPath { get; set; }

        /// <summary>
        /// Scrolls sideways itself, headings and rows together, with the vertical scrollbar staying at the
        /// right edge of the card. Set once, in XAML.
        /// </summary>
        public bool ScrollsSideways { get; set; }

        /// <summary>Shorter rows, for small reference lists inside a card.</summary>
        public bool IsCompact { get; set; }

        private readonly ListView _list;
        private readonly TextBlock _empty;
        private GridView _view;
        private ListViewItem _pressedRow;
        private readonly List<RecordColumn> _shown = new List<RecordColumn>(); // index-aligned with _view.Columns
        private readonly List<TextBlock> _titles = new List<TextBlock>();       // likewise, for the sort mark

        public RecordTable()
        {
            _list = new ListView
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                SelectionMode = SelectionMode.Single,
                IsSynchronizedWithCurrentItem = false
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(_list, true);
            VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);

            _list.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(ItemsSource)) { Source = this });
            _list.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(SelectedItem)) { Source = this, Mode = BindingMode.TwoWay });

            _list.PreviewMouseLeftButtonDown += (s, e) => _pressedRow = FindClickedRow(e.OriginalSource);
            _list.PreviewMouseLeftButtonUp += List_MouseUp;
            _list.KeyDown += List_KeyDown;
            _list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(List_Click));
            ((INotifyCollectionChanged)_list.Items).CollectionChanged += (s, e) => UpdateEmpty();

            _empty = new TextBlock
            {
                Text = "Nothing to show.",
                FontFamily = new FontFamily("Montserrat"),
                FontSize = 12,
                Opacity = 0.5,
                Margin = new Thickness(6, 48, 6, 12),
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };
            _empty.SetResourceReference(TextBlock.ForegroundProperty, "LightAccentBrush");

            ContentPresenter footer = new ContentPresenter();
            footer.SetBinding(ContentPresenter.ContentProperty, new Binding(nameof(FooterContent)) { Source = this });

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(footer, 1);
            root.Children.Add(_list);
            root.Children.Add(_empty);
            root.Children.Add(footer);
            Content = root;

            Loaded += (s, e) => Build();
            SizeChanged += (s, e) => SizeColumns();
        }

        private static void OnEmptyTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RecordTable table)
                table._empty.Text = e.NewValue as string;
        }

        /// <summary>Creates the GridView from <see cref="Columns"/>. Once: the column set is part of the page, not data.</summary>
        private void Build()
        {
            if (_view != null)
            {
                SizeColumns();
                return;
            }

            HashSet<string> hidden = new HashSet<string>(HiddenColumns ?? Enumerable.Empty<string>());
            _shown.Clear();
            _titles.Clear();
            _shown.AddRange(Columns.Where(c => c.Key == null || !hidden.Contains(c.Key)));

            Style headerStyle = FindStyle("RecordTableHeaderStyle");
            bool hasGroups = _shown.Any(c => !string.IsNullOrEmpty(c.Group));

            _view = new GridView { AllowsColumnReorder = false, ColumnHeaderContainerStyle = headerStyle };

            foreach (RecordColumn column in _shown)
            {
                Style alignedHeader = new Style(typeof(GridViewColumnHeader), headerStyle);
                alignedHeader.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, column.Alignment));

                if (column.SortKey != null && SortCommand != null)
                    alignedHeader.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));

                StackPanel header = BuildHeader(column, hasGroups);
                _titles.Add((TextBlock)header.Children[header.Children.Count - 1]);

                _view.Columns.Add(new GridViewColumn
                {
                    Header = header,
                    HeaderContainerStyle = alignedHeader,
                    CellTemplate = column.CellTemplate ?? BuildTextTemplate(column),
                    Width = column.Width.IsStar ? MinStarColumnWidth : column.Width.Value
                });
            }

            if (ScrollsSideways)
                ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Auto);

            _list.ItemContainerStyle = BuildRowStyle();
            _list.View = _view;

            SizeColumns();
            UpdateEmpty();
            UpdateSortMarks();
        }

        private static void OnSortChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RecordTable table)
                table.UpdateSortMarks();
        }

        private void UpdateSortMarks()
        {
            for (int i = 0; i < _titles.Count; i++)
            {
                string title = (_shown[i].Header ?? string.Empty).ToUpper(CultureInfo.CurrentCulture);
                bool isSorted = _shown[i].SortKey != null && _shown[i].SortKey == SortedBy;

                _titles[i].Text = isSorted ? title + (SortDescending ? " ▼" : " ▲") : title;
                _titles[i].Opacity = isSorted ? 1.0 : 0.7;
            }
        }

        // A heading is a button, so its click bubbles up here. Buttons inside cells do too, and are not headings.
        private void List_Click(object sender, RoutedEventArgs e)
        {
            if (!(e.OriginalSource is GridViewColumnHeader header) || header.Column == null)
                return;

            int index = _view.Columns.IndexOf(header.Column);
            string key = index >= 0 ? _shown[index].SortKey : null;

            if (key != null && SortCommand != null && SortCommand.CanExecute(key))
                SortCommand.Execute(key);
        }

        private Style BuildRowStyle()
        {
            Style style = new Style(typeof(ListViewItem), FindStyle("RecordTableRowStyle"));

            if (IsCompact)
                style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 34.0));

            if (!string.IsNullOrEmpty(RowEdgeBrushPath))
                style.Setters.Add(new Setter(FrameworkElement.TagProperty, new Binding(RowEdgeBrushPath)));

            if (!string.IsNullOrEmpty(RowDimPath))
            {
                DataTrigger dim = new DataTrigger { Binding = new Binding(RowDimPath), Value = true };
                dim.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
                style.Triggers.Add(dim);
            }

            if (!string.IsNullOrEmpty(RowGroupPath))
            {
                DataTrigger group = new DataTrigger { Binding = new Binding(RowGroupPath), Value = true };
                group.Setters.Add(new Setter(Control.BackgroundProperty, Application.Current?.Resources["TableGroupRowBrush"]));
                style.Triggers.Add(group);
            }

            if (RowCommand != null)
                style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));

            return style;
        }

        private static StackPanel BuildHeader(RecordColumn column, bool hasGroups)
        {
            StackPanel panel = new StackPanel();

            // Every heading gets the caption line when any column has one, so the titles stay on one baseline.
            if (hasGroups)
                panel.Children.Add(HeaderText((column.Group ?? string.Empty), 9.5, 0.4, column.Alignment));

            panel.Children.Add(HeaderText(column.Header ?? string.Empty, 10.5, 0.7, column.Alignment));
            return panel;
        }

        private static TextBlock HeaderText(string text, double size, double opacity, HorizontalAlignment alignment)
        {
            return new TextBlock
            {
                Text = text.ToUpper(CultureInfo.CurrentCulture),
                FontSize = size,
                FontWeight = FontWeights.SemiBold,
                Opacity = opacity,
                HorizontalAlignment = alignment,
                MinHeight = size + 2
            };
        }

        private static DataTemplate BuildTextTemplate(RecordColumn column)
        {
            bool isRight = column.Alignment == HorizontalAlignment.Right;
            Style textStyle = column.TextStyle ?? FindStyle(isRight ? "TableCellNumber" : "TableCellText");

            FrameworkElementFactory text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetValue(FrameworkElement.StyleProperty, textStyle);
            if (isRight)
                text.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);
            if (column.Binding != null)
                text.SetBinding(TextBlock.TextProperty, column.Binding);

            if (column.Prefix == null && string.IsNullOrEmpty(column.Unit))
                return new DataTemplate { VisualTree = text };

            return BuildUnitTemplate(column, text);
        }

        // The value with its unit in muted text beside it. A cell with nothing in it (the lone en dash)
        // shows no unit.
        private static DataTemplate BuildUnitTemplate(RecordColumn column, FrameworkElementFactory value)
        {
            FrameworkElementFactory line = new FrameworkElementFactory(typeof(StackPanel));
            line.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            line.SetValue(FrameworkElement.HorizontalAlignmentProperty, column.Alignment);

            List<string> units = new List<string>();

            if (column.Prefix != null)
            {
                FrameworkElementFactory prefix = BuildUnit("Prefix", new Thickness(0));
                prefix.SetBinding(TextBlock.TextProperty, column.Prefix);
                line.AppendChild(prefix);
                units.Add("Prefix");
            }

            line.AppendChild(value);

            if (!string.IsNullOrEmpty(column.Unit))
            {
                FrameworkElementFactory unit = BuildUnit("Unit", new Thickness(3, 0, 0, 0));
                unit.SetValue(TextBlock.TextProperty, column.Unit);
                line.AppendChild(unit);
                units.Add("Unit");
            }

            DataTemplate template = new DataTemplate { VisualTree = line };

            DataTrigger empty = new DataTrigger { Binding = column.Binding, Value = "\u2013" };
            foreach (string name in units)
                empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed, name));
            template.Triggers.Add(empty);

            return template;
        }

        private static FrameworkElementFactory BuildUnit(string name, Thickness margin)
        {
            FrameworkElementFactory unit = new FrameworkElementFactory(typeof(TextBlock), name);
            unit.SetValue(FrameworkElement.StyleProperty, FindStyle("TableCellUnit"));
            unit.SetValue(FrameworkElement.MarginProperty, margin);
            return unit;
        }

        private static Style FindStyle(string key) => Application.Current?.Resources[key] as Style;

        /// <summary>Shares the width left after the pixel columns among the star columns (GridView has no star sizing of its own).</summary>
        private void SizeColumns()
        {
            if (_view == null || ActualWidth <= 0)
                return;

            double fixedWidth = _shown.Where(c => !c.Width.IsStar).Sum(c => c.Width.Value);
            double stars = _shown.Where(c => c.Width.IsStar).Sum(c => c.Width.Value);
            if (stars <= 0)
                return;

            double left = ActualWidth - fixedWidth - ScrollBarAllowance;

            for (int i = 0; i < _shown.Count && i < _view.Columns.Count; i++)
            {
                if (_shown[i].Width.IsStar)
                    _view.Columns[i].Width = Math.Max(MinStarColumnWidth, left * _shown[i].Width.Value / stars);
            }
        }

        private void UpdateEmpty()
        {
            _empty.Visibility = _list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void List_MouseUp(object sender, MouseButtonEventArgs e)
        {
            ListViewItem row = FindClickedRow(e.OriginalSource);

            // The press must have been on the same row: the click that closes a cell's open dropdown is
            // pressed on the dropdown and released over a row, and must not open that row.
            bool isClick = row != null && row == _pressedRow;
            _pressedRow = null;

            if (isClick)
                RunRowCommand(row.DataContext);
        }

        // Walks up from what was clicked: a button or dropdown inside a cell keeps its own click (null);
        // otherwise the row it is in.
        private static ListViewItem FindClickedRow(object originalSource)
        {
            DependencyObject source = originalSource as DependencyObject;

            while (source != null && !(source is ListViewItem))
            {
                if (source is ButtonBase || source is ComboBox || source is ComboInput)
                    return null;

                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }

            return source as ListViewItem;
        }

        private void List_KeyDown(object sender, KeyEventArgs e)
        {
            // Enter typed into a cell's text field belongs to that field
            if (e.Key == Key.Enter && _list.SelectedItem != null && !(e.OriginalSource is TextBoxBase))
            {
                RunRowCommand(_list.SelectedItem);
                e.Handled = true;
            }
        }

        private void RunRowCommand(object item)
        {
            if (RowCommand != null && RowCommand.CanExecute(item))
                RowCommand.Execute(item);
        }
    }
}
