using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>
    /// Interaction logic for PriceInput.xaml
    /// </summary>
    public partial class PriceInput : UserControl
    {
        // Dependency properties
        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(
                nameof(Label),
                typeof(string),
                typeof(PriceInput),
                new PropertyMetadata(null));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(double),
                typeof(PriceInput),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        /// <summary>How much one click of the up/down stepper moves the value. 0 (the default) = no stepper shown.</summary>
        public static readonly DependencyProperty StepProperty =
            DependencyProperty.Register(
                nameof(Step),
                typeof(double),
                typeof(PriceInput),
                new PropertyMetadata(0.0, OnStepChanged));

        /// <summary>Lowest value the stepper will go down to.</summary>
        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(
                nameof(Minimum),
                typeof(double),
                typeof(PriceInput),
                new PropertyMetadata(0.0));

        public double Step
        {
            get { return (double)GetValue(StepProperty); }
            set { SetValue(StepProperty, value); }
        }

        public double Minimum
        {
            get { return (double)GetValue(MinimumProperty); }
            set { SetValue(MinimumProperty, value); }
        }

        private static void OnStepChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PriceInput input && input.StepperHost != null)
                input.StepperHost.Visibility = input.Step > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void StepUp_Click(object sender, RoutedEventArgs e)
        {
            Value = Math.Round(Value + Step, 2);
        }

        private void StepDown_Click(object sender, RoutedEventArgs e)
        {
            Value = Math.Round(Math.Max(Minimum, Value - Step), 2);
        }

        // Public properties
        public string Label
        {
            get { return (string)GetValue(LabelProperty); }
            set { SetValue(LabelProperty, value); }
        }

        public double Value
        {
            get { return (double)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        // Constructor
        public PriceInput()
        {
            InitializeComponent();
        }

        // Handle TextBox input and convert it to a numeric value
        private void PriceInput_OnPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // Allow numbers, backspace, and decimal points
            e.Handled = !IsValidInput(sender as TextBox, e.Text);
        }

        // Method to validate input (only allow numeric input, and one decimal point)
        private bool IsValidInput(TextBox textBox, string input)
        {
            // Get the current text of the TextBox
            string currentText = textBox.Text + input;
            decimal parsedValue;

            // Try parsing as a valid decimal currency value
            return decimal.TryParse(currentText, NumberStyles.Currency, CultureInfo.CurrentCulture, out parsedValue);
        }
    }
}
