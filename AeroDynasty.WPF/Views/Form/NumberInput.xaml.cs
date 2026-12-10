using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>
    /// A quantity input restricted to whole non-negative numbers (below Minimum, per its own DP -
    /// see below), typed directly or adjusted with -/+ buttons. Replaces ComboInput (a searchable
    /// dropdown list of every valid number) for quantity fields, where a plain numeric field is a
    /// much better fit than picking from a list.
    /// </summary>
    public partial class NumberInput : UserControl
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(int),
                typeof(NumberInput),
                new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(
                nameof(Label),
                typeof(string),
                typeof(NumberInput),
                new PropertyMetadata(null));

        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(
                nameof(Minimum),
                typeof(int),
                typeof(NumberInput),
                new PropertyMetadata(0));

        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register(
                nameof(Maximum),
                typeof(int),
                typeof(NumberInput),
                new PropertyMetadata(int.MaxValue));

        public int Value
        {
            get => (int)GetValue(ValueProperty);
            set => SetValue(ValueProperty, Clamp(value));
        }

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public int Minimum
        {
            get => (int)GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        public int Maximum
        {
            get => (int)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        public NumberInput()
        {
            InitializeComponent();

            // OnValueChanged only fires when a binding sets Value to something other than the DP's
            // own CLR default (0) - if the bound initial value happens to actually be 0, that callback
            // never runs and the TextBox would be left showing its own default (empty), not "0".
            // Loaded always syncs the display regardless of that edge case.
            Loaded += (s, e) => ValueTextBox.Text = Value.ToString();
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NumberInput input)
                input.ValueTextBox.Text = e.NewValue.ToString();
        }

        private int Clamp(int value)
        {
            return Math.Max(Minimum, Math.Min(Maximum, value));
        }

        private void DecrementButton_Click(object sender, RoutedEventArgs e)
        {
            Value = Value - 1;
        }

        private void IncrementButton_Click(object sender, RoutedEventArgs e)
        {
            Value = Value + 1;
        }

        /// <summary>
        /// Only digits get through - no minus sign, no decimal point, so a negative or fractional
        /// value can never even be typed in the first place (Clamp/Minimum still guards the
        /// buttons and pasted text, but typing itself never needs guarding against sign at all).
        /// </summary>
        private void ValueTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            foreach (char c in e.Text)
            {
                if (!char.IsDigit(c))
                {
                    e.Handled = true;
                    return;
                }
            }
        }

        private void ValueTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (!e.DataObject.GetDataPresent(typeof(string)))
            {
                e.CancelCommand();
                return;
            }

            string pasted = (string)e.DataObject.GetData(typeof(string));

            if (string.IsNullOrEmpty(pasted) || !int.TryParse(pasted, out _))
                e.CancelCommand();
        }

        private void ValueTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(ValueTextBox.Text, out int parsed))
                parsed = Minimum;

            // Setting Value re-clamps and (via OnValueChanged) snaps the displayed text back to the
            // clamped result - covers both "typed something out of range" and "typed nothing at all".
            Value = parsed;
        }
    }
}
