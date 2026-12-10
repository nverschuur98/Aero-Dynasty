using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>
    /// A time-of-day field ("08:00") with an up/down stepper built into the same box. Type a time, or
    /// step it by <see cref="StepMinutes"/> (stepping wraps around midnight). The value is always kept
    /// within one day; typing something unreadable puts the previous value back.
    /// </summary>
    public partial class TimeInput : UserControl
    {
        private static readonly TimeSpan _day = TimeSpan.FromDays(1);

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(nameof(Label), typeof(string), typeof(TimeInput), new PropertyMetadata(null));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(TimeSpan),
                typeof(TimeInput),
                new FrameworkPropertyMetadata(TimeSpan.Zero, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        /// <summary>How many minutes one click of the stepper moves the time.</summary>
        public static readonly DependencyProperty StepMinutesProperty =
            DependencyProperty.Register(nameof(StepMinutes), typeof(int), typeof(TimeInput), new PropertyMetadata(5));

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public TimeSpan Value
        {
            get => (TimeSpan)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public int StepMinutes
        {
            get => (int)GetValue(StepMinutesProperty);
            set => SetValue(StepMinutesProperty, value);
        }

        public TimeInput()
        {
            InitializeComponent();
            ShowValue();
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            (d as TimeInput)?.ShowValue();
        }

        private static TimeSpan Wrap(TimeSpan time)
        {
            double minutes = ((time.TotalMinutes % _day.TotalMinutes) + _day.TotalMinutes) % _day.TotalMinutes;
            return TimeSpan.FromMinutes(Math.Floor(minutes));
        }

        private void ShowValue()
        {
            if (TimeBox != null)
                TimeBox.Text = Wrap(Value).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>Reads "8:05", "08:05", "805" or "0805"; false if it isn't a time.</summary>
        private static bool TryParse(string text, out TimeSpan time)
        {
            time = TimeSpan.Zero;
            text = (text ?? string.Empty).Trim();

            if (text.Length == 0)
                return false;

            if (!text.Contains(":") && text.All(char.IsDigit) && (text.Length == 3 || text.Length == 4))
                text = text.Substring(0, text.Length - 2) + ":" + text.Substring(text.Length - 2);

            if (!TimeSpan.TryParseExact(text, new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out time))
                return false;

            return time >= TimeSpan.Zero && time < _day;
        }

        private void Commit()
        {
            if (TryParse(TimeBox.Text, out TimeSpan parsed))
                Value = parsed;

            ShowValue(); // either the new value, or the old one put back
        }

        private void TimeBox_LostFocus(object sender, RoutedEventArgs e)
        {
            Commit();
        }

        private void TimeBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                Commit();
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                Step(+1);
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                Step(-1);
                e.Handled = true;
            }
        }

        private void StepUp_Click(object sender, RoutedEventArgs e)
        {
            Step(+1);
        }

        private void StepDown_Click(object sender, RoutedEventArgs e)
        {
            Step(-1);
        }

        /// <summary>Moves to the next/previous step boundary (so 11:07 steps to 11:10, not 11:12).</summary>
        private void Step(int direction)
        {
            int step = Math.Max(1, StepMinutes);
            double current = Wrap(Value).TotalMinutes;
            double snapped = direction > 0
                ? (Math.Floor(current / step) + 1) * step
                : (Math.Ceiling(current / step) - 1) * step;

            Value = Wrap(TimeSpan.FromMinutes(snapped));
        }
    }
}
