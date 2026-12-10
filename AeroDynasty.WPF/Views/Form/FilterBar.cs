using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using AeroDynasty.Core.Utilities;
using AeroDynasty.WPF.Views.Menu;

// Inside a control, the bare name "TextInput" means the inherited UIElement.TextInput EVENT, not our
// TextInput field control (CS0079), so the control is referred to by this alias.
using TextField = AeroDynasty.WPF.Views.Form.TextInput;

namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>
    /// A search field with its filter buttons as one unit, for the top of a table. It is built from the
    /// existing TextInput and compact MenuButtons: the buttons sit flush beside the field and are given its
    /// height, so the two never share a row at different heights. With no <see cref="Filters"/> it is just
    /// the search field.
    /// </summary>
    public class FilterBar : UserControl
    {
        // MenuButton's template has a 1px top margin, so 35 gives a visible 34px box - the height of the field.
        private const double ButtonHeight = 35;

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(nameof(Label), typeof(string), typeof(FilterBar), new PropertyMetadata("Search"));

        public static readonly DependencyProperty SearchTextProperty =
            DependencyProperty.Register(nameof(SearchText), typeof(string), typeof(FilterBar),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public static readonly DependencyProperty FiltersProperty =
            DependencyProperty.Register(nameof(Filters), typeof(IEnumerable<FilterOption>), typeof(FilterBar),
                new PropertyMetadata(null, OnFiltersChanged));

        public static readonly DependencyProperty SelectedKeyProperty =
            DependencyProperty.Register(nameof(SelectedKey), typeof(string), typeof(FilterBar),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedKeyChanged));

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public string SearchText
        {
            get => (string)GetValue(SearchTextProperty);
            set => SetValue(SearchTextProperty, value);
        }

        public IEnumerable<FilterOption> Filters
        {
            get => (IEnumerable<FilterOption>)GetValue(FiltersProperty);
            set => SetValue(FiltersProperty, value);
        }

        public string SelectedKey
        {
            get => (string)GetValue(SelectedKeyProperty);
            set => SetValue(SelectedKeyProperty, value);
        }

        private readonly StackPanel _buttons;

        public FilterBar()
        {
            TextField search = new TextField { Width = 280 };
            search.SetBinding(TextField.LabelProperty, new Binding(nameof(Label)) { Source = this });
            search.SetBinding(TextField.ValueProperty, new Binding(nameof(SearchText))
            {
                Source = this,
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            _buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            row.Children.Add(search);
            row.Children.Add(_buttons);
            Content = row;
        }

        private static void OnFiltersChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as FilterBar)?.BuildButtons();
        }

        private static void OnSelectedKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as FilterBar)?.UpdateActive();
        }

        private void BuildButtons()
        {
            List<FilterOption> options = Filters == null ? new List<FilterOption>() : Filters.ToList();
            List<MenuButton> existing = _buttons.Children.OfType<MenuButton>().ToList();

            // Same buttons with new counts (a page that refreshes while the game runs): only relabel them,
            // so a click is never lost to a button swapped out under the mouse.
            if (existing.Count == options.Count && existing.Select(b => b.Tag as string).SequenceEqual(options.Select(o => o.Key)))
            {
                for (int i = 0; i < existing.Count; i++)
                    existing[i].Label = options[i].Label;

                return;
            }

            _buttons.Children.Clear();

            foreach (FilterOption option in options)
            {
                string key = option.Key;
                MenuButton button = new MenuButton
                {
                    Label = option.Label,
                    Height = ButtonHeight,
                    IsCompact = true,
                    Tag = key,
                    Command = new RelayCommand(() => SelectedKey = key)
                };
                _buttons.Children.Add(button);
            }

            UpdateActive();
        }

        private void UpdateActive()
        {
            foreach (object child in _buttons.Children)
            {
                if (child is MenuButton button)
                    button.IsActive = Equals(button.Tag as string, SelectedKey);
            }
        }
    }
}
