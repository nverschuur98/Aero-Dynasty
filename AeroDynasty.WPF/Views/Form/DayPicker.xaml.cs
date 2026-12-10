using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>
    /// Pick any combination of weekdays: seven toggle chips (Monday first) plus Weekdays / Every day /
    /// Weekend / Clear shortcuts. The selection is a single bitmask (<see cref="SelectedMask"/>, bit 0 =
    /// Monday ... bit 6 = Sunday) so it binds two-way like any other value; use
    /// <see cref="DaysFromMask"/>/<see cref="MaskFromDays"/> to convert to and from DayOfWeek lists.
    /// </summary>
    public partial class DayPicker : UserControl
    {
        public const int Weekdays = 0b0011111;
        public const int Weekend = 0b1100000;
        public const int EveryDay = 0b1111111;

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(nameof(Label), typeof(string), typeof(DayPicker), new PropertyMetadata(null));

        public static readonly DependencyProperty SelectedMaskProperty =
            DependencyProperty.Register(
                nameof(SelectedMask),
                typeof(int),
                typeof(DayPicker),
                new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnMaskChanged));

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        /// <summary>Bit 0 = Monday ... bit 6 = Sunday.</summary>
        public int SelectedMask
        {
            get => (int)GetValue(SelectedMaskProperty);
            set => SetValue(SelectedMaskProperty, value);
        }

        private readonly ToggleButton[] _chips;

        public DayPicker()
        {
            InitializeComponent();

            _chips = new[] { Day0, Day1, Day2, Day3, Day4, Day5, Day6 };

            WeekdaysButton.Command = new RelayCommand(() => SelectedMask = Weekdays);
            EveryDayButton.Command = new RelayCommand(() => SelectedMask = EveryDay);
            WeekendButton.Command = new RelayCommand(() => SelectedMask = Weekend);
            ClearButton.Command = new RelayCommand(() => SelectedMask = 0);

            SyncChips();
        }

        /// <summary>The weekdays in a mask, Monday first.</summary>
        public static IEnumerable<DayOfWeek> DaysFromMask(int mask)
        {
            DayOfWeek[] order =
            {
                DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
            };

            for (int i = 0; i < order.Length; i++)
            {
                if ((mask & (1 << i)) != 0)
                    yield return order[i];
            }
        }

        public static int MaskFromDays(IEnumerable<DayOfWeek> days)
        {
            int mask = 0;

            foreach (DayOfWeek day in days)
                mask |= 1 << (((int)day + 6) % 7); // Monday = bit 0, Sunday = bit 6

            return mask;
        }

        private static void OnMaskChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as DayPicker)?.SyncChips();
        }

        private void SyncChips()
        {
            if (_chips == null)
                return;

            for (int i = 0; i < _chips.Length; i++)
                _chips[i].IsChecked = (SelectedMask & (1 << i)) != 0;
        }

        private void Day_Click(object sender, RoutedEventArgs e)
        {
            int mask = 0;

            for (int i = 0; i < _chips.Length; i++)
            {
                if (_chips[i].IsChecked == true)
                    mask |= 1 << i;
            }

            SelectedMask = mask;
        }
    }
}
