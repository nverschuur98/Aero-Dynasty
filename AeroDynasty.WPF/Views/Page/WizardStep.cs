using System;
using System.Windows;
using System.Windows.Controls;

namespace AeroDynasty.WPF.Views.Page
{
    /// <summary>
    /// One step in a <see cref="Wizard"/>. Carries the step's content plus its milestone
    /// <see cref="Header"/> label and an <see cref="IsValid"/> flag the parent wizard uses to gate
    /// the Next / Finish button while this step is the active one.
    ///
    /// <para>
    /// A WizardStep is declared inside a <see cref="Wizard"/>'s <c>Steps</c> collection in XAML and
    /// is never templated itself - the plain <see cref="ContentControl"/> presentation of its
    /// <see cref="ContentControl.Content"/> is all it needs. The wizard re-parents each step into its
    /// own content host at load time; see <see cref="Wizard"/> for why that is done in code rather
    /// than through an ItemsControl / ContentPresenter binding.
    /// </para>
    /// </summary>
    public class WizardStep : ContentControl
    {
        static WizardStep()
        {
            // A step fills the wizard's content area by default (both axes), so a step laid out as a
            // Grid with a '*' row can grow to the full pane height. Step content is still free to
            // set its own alignment.
            HorizontalContentAlignmentProperty.OverrideMetadata(
                typeof(WizardStep),
                new FrameworkPropertyMetadata(HorizontalAlignment.Stretch));
            VerticalContentAlignmentProperty.OverrideMetadata(
                typeof(WizardStep),
                new FrameworkPropertyMetadata(VerticalAlignment.Stretch));
        }

        /// <summary>Short label shown under this step's marker in the wizard's milestone strip.</summary>
        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register(
                nameof(Header),
                typeof(string),
                typeof(WizardStep),
                new PropertyMetadata(null));

        public string Header
        {
            get => (string)GetValue(HeaderProperty);
            set => SetValue(HeaderProperty, value);
        }

        /// <summary>
        /// When false, the wizard disables its Next button (or the Finish button, on the last step)
        /// while this step is active. Defaults to true, so a step with no validation always advances.
        /// </summary>
        public static readonly DependencyProperty IsValidProperty =
            DependencyProperty.Register(
                nameof(IsValid),
                typeof(bool),
                typeof(WizardStep),
                new PropertyMetadata(true, OnIsValidChanged));

        public bool IsValid
        {
            get => (bool)GetValue(IsValidProperty);
            set => SetValue(IsValidProperty, value);
        }

        /// <summary>
        /// Raised whenever <see cref="IsValid"/> changes. The parent wizard subscribes so the
        /// Next / Finish button's enabled state tracks the active step's validity live - it can't
        /// lean on ICommand.CanExecute for this, since RelayCommand.CanExecuteChanged is never
        /// raised anywhere in this codebase.
        /// </summary>
        public event EventHandler ValidityChanged;

        private static void OnIsValidChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((WizardStep)d).ValidityChanged?.Invoke(d, EventArgs.Empty);
        }
    }
}
