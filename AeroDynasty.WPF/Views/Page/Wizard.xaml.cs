using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.WPF.Views.Page
{
    /// <summary>
    /// A strict linear, multi-step form host. Declare <see cref="WizardStep"/> children inside the
    /// <see cref="Steps"/> property; the wizard renders a milestone strip across the top, shows one
    /// step at a time, and drives Back / Next navigation plus an optional Cancel and a terminal
    /// Finish action.
    ///
    /// <para>
    /// <b>Why steps are moved in code, not bound.</b> The steps are re-parented from
    /// <see cref="Steps"/> into <c>StepHost</c> in <see cref="SyncSteps"/>, and the milestone strip
    /// is built element-by-element in <see cref="BuildHeader"/> - deliberately not via an
    /// ItemsControl / ContentPresenter bound back to <see cref="Steps"/>. Re-hosting a
    /// UserControl-owned content collection through a <c>{Binding …, RelativeSource=AncestorType=UserControl}</c>
    /// ContentPresenter is exactly the pattern that makes an <c>x:Name</c> inside the hosted content
    /// throw "…already had a name registered when it was defined in another scope" at parse time
    /// (the sibling <see cref="Wrapper"/> control has this limitation). Re-parenting after load keeps
    /// every step's names in the consumer's namescope, so step content can use <c>x:Name</c> /
    /// <c>ElementName</c> freely.
    /// </para>
    ///
    /// <para>
    /// <b>Why the Next button state is event-driven.</b> Next / Finish enablement follows the active
    /// <see cref="WizardStep.IsValid"/> live via <see cref="WizardStep.ValidityChanged"/>. It is not
    /// driven by <see cref="ICommand.CanExecute"/>, because <see cref="RelayCommand"/> never raises
    /// CanExecuteChanged anywhere in this codebase, so a command-gated button would go stale.
    /// </para>
    /// </summary>
    public partial class Wizard : UserControl
    {
        private readonly ObservableCollection<WizardStep> _steps = new ObservableCollection<WizardStep>();

        private readonly RelayCommand _backCommand;
        private readonly RelayCommand _nextCommand;
        private readonly RelayCommand _cancelCommand;

        // Highest step index the user has reached, so AllowStepSelection only lets them jump back to
        // steps they've already seen, never skip ahead.
        private int _maxReached;
        private bool _stepsSynced;

        // The palette is app-global (Colors.xaml, merged in App.xaml). Resolved once, on the first
        // header build after the control is in the visual tree.
        private Brush _accentBrush;
        private Brush _idleBrush;
        private Brush _markerFillBrush;
        private Brush _lightTextBrush;

        public Wizard()
        {
            InitializeComponent();

            _backCommand = new RelayCommand(GoBack);
            _nextCommand = new RelayCommand(GoNext);
            _cancelCommand = new RelayCommand(DoCancel);

            BackButton.Command = _backCommand;
            NextButton.Command = _nextCommand;
            NextButton.IsPrimary = true; // Next / Finish is always the primary call to action
            CancelButton.Command = _cancelCommand;

            _steps.CollectionChanged += OnStepsCollectionChanged;

            Loaded += (s, e) =>
            {
                SyncSteps();
                Refresh();
            };
        }

        /// <summary>
        /// The wizard's steps, in order. Get-only: populate it in XAML with a
        /// <c>&lt;Page:Wizard.Steps&gt;</c> property element holding the <see cref="WizardStep"/>s.
        /// </summary>
        public ObservableCollection<WizardStep> Steps => _steps;

        #region Dependency properties

        /// <summary>Zero-based index of the visible step. Two-way by default.</summary>
        public static readonly DependencyProperty CurrentIndexProperty =
            DependencyProperty.Register(
                nameof(CurrentIndex),
                typeof(int),
                typeof(Wizard),
                new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnNavPropertyChanged));

        public int CurrentIndex
        {
            get => (int)GetValue(CurrentIndexProperty);
            set => SetValue(CurrentIndexProperty, value);
        }

        /// <summary>
        /// Invoked when Next is pressed on the last step - subject to the last step's
        /// <see cref="WizardStep.IsValid"/> and to <see cref="CanFinish"/>.
        /// </summary>
        public static readonly DependencyProperty FinishCommandProperty =
            DependencyProperty.Register(nameof(FinishCommand), typeof(ICommand), typeof(Wizard), new PropertyMetadata(null));

        public ICommand FinishCommand
        {
            get => (ICommand)GetValue(FinishCommandProperty);
            set => SetValue(FinishCommandProperty, value);
        }

        /// <summary>Label for the terminal button shown on the last step. Defaults to "Finish".</summary>
        public static readonly DependencyProperty FinishLabelProperty =
            DependencyProperty.Register(nameof(FinishLabel), typeof(string), typeof(Wizard), new PropertyMetadata("Finish", OnNavPropertyChanged));

        public string FinishLabel
        {
            get => (string)GetValue(FinishLabelProperty);
            set => SetValue(FinishLabelProperty, value);
        }

        /// <summary>No panel of its own (no background or inset), for a wizard inside a popup.</summary>
        public static readonly DependencyProperty IsFlatProperty =
            DependencyProperty.Register(nameof(IsFlat), typeof(bool), typeof(Wizard), new PropertyMetadata(false));

        public bool IsFlat
        {
            get => (bool)GetValue(IsFlatProperty);
            set => SetValue(IsFlatProperty, value);
        }

        /// <summary>Hides the milestone strip, for a short wizard whose buttons say where they lead.</summary>
        public static readonly DependencyProperty ShowStepsProperty =
            DependencyProperty.Register(nameof(ShowSteps), typeof(bool), typeof(Wizard), new PropertyMetadata(true));

        public bool ShowSteps
        {
            get => (bool)GetValue(ShowStepsProperty);
            set => SetValue(ShowStepsProperty, value);
        }

        /// <summary>Shown in the footer, left of the Back / Next buttons: a running total, for instance.</summary>
        public static readonly DependencyProperty FooterContentProperty =
            DependencyProperty.Register(nameof(FooterContent), typeof(object), typeof(Wizard), new PropertyMetadata(null));

        public object FooterContent
        {
            get => GetValue(FooterContentProperty);
            set => SetValue(FooterContentProperty, value);
        }

        /// <summary>
        /// Extra gate on the Finish action, on top of the last step's <see cref="WizardStep.IsValid"/>.
        /// Bind this to a "whole form is valid" flag when the last step is a read-only review.
        /// </summary>
        public static readonly DependencyProperty CanFinishProperty =
            DependencyProperty.Register(nameof(CanFinish), typeof(bool), typeof(Wizard), new PropertyMetadata(true, OnNavPropertyChanged));

        public bool CanFinish
        {
            get => (bool)GetValue(CanFinishProperty);
            set => SetValue(CanFinishProperty, value);
        }

        /// <summary>Optional. When set, a Cancel button is shown throughout; pressing it runs this command.</summary>
        public static readonly DependencyProperty CancelCommandProperty =
            DependencyProperty.Register(nameof(CancelCommand), typeof(ICommand), typeof(Wizard), new PropertyMetadata(null, OnNavPropertyChanged));

        public ICommand CancelCommand
        {
            get => (ICommand)GetValue(CancelCommandProperty);
            set => SetValue(CancelCommandProperty, value);
        }

        public static readonly DependencyProperty CancelLabelProperty =
            DependencyProperty.Register(nameof(CancelLabel), typeof(string), typeof(Wizard), new PropertyMetadata("Cancel", OnNavPropertyChanged));

        public string CancelLabel
        {
            get => (string)GetValue(CancelLabelProperty);
            set => SetValue(CancelLabelProperty, value);
        }

        public static readonly DependencyProperty NextLabelProperty =
            DependencyProperty.Register(nameof(NextLabel), typeof(string), typeof(Wizard), new PropertyMetadata("Next", OnNavPropertyChanged));

        public string NextLabel
        {
            get => (string)GetValue(NextLabelProperty);
            set => SetValue(NextLabelProperty, value);
        }

        public static readonly DependencyProperty BackLabelProperty =
            DependencyProperty.Register(nameof(BackLabel), typeof(string), typeof(Wizard), new PropertyMetadata("Back", OnNavPropertyChanged));

        public string BackLabel
        {
            get => (string)GetValue(BackLabelProperty);
            set => SetValue(BackLabelProperty, value);
        }

        /// <summary>
        /// When true, an already-visited milestone marker can be clicked to jump back to that step.
        /// Defaults to false (strict linear - Back / Next only).
        /// </summary>
        public static readonly DependencyProperty AllowStepSelectionProperty =
            DependencyProperty.Register(nameof(AllowStepSelection), typeof(bool), typeof(Wizard), new PropertyMetadata(false, OnNavPropertyChanged));

        public bool AllowStepSelection
        {
            get => (bool)GetValue(AllowStepSelectionProperty);
            set => SetValue(AllowStepSelectionProperty, value);
        }

        private static void OnNavPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((Wizard)d).Refresh();
        }

        #endregion

        #region Step wiring

        private void OnStepsCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
                foreach (WizardStep step in e.OldItems)
                    step.ValidityChanged -= OnStepValidityChanged;

            if (e.NewItems != null)
                foreach (WizardStep step in e.NewItems)
                    step.ValidityChanged += OnStepValidityChanged;

            _stepsSynced = false;
            Refresh();
        }

        private void OnStepValidityChanged(object sender, EventArgs e) => Refresh();

        /// <summary>
        /// Move every step from <see cref="Steps"/> into <c>StepHost</c> exactly once, and drop any
        /// host child no longer in the collection. All steps stay parented at the same time; only
        /// their <see cref="UIElement.Visibility"/> changes as the user navigates.
        /// </summary>
        private void SyncSteps()
        {
            if (StepHost == null || _stepsSynced)
                return;

            for (int i = StepHost.Children.Count - 1; i >= 0; i--)
            {
                if (StepHost.Children[i] is WizardStep existing && !_steps.Contains(existing))
                    StepHost.Children.RemoveAt(i);
            }

            foreach (WizardStep step in _steps)
            {
                if (!StepHost.Children.Contains(step))
                    StepHost.Children.Add(step);
            }

            _stepsSynced = true;
        }

        #endregion

        #region Navigation

        private WizardStep ActiveStep =>
            (_steps.Count > 0 && CurrentIndex >= 0 && CurrentIndex < _steps.Count) ? _steps[CurrentIndex] : null;

        private void GoBack()
        {
            if (CurrentIndex > 0)
                CurrentIndex--;
        }

        private void GoNext()
        {
            WizardStep step = ActiveStep;
            if (step == null || !step.IsValid)
                return;

            bool onLastStep = CurrentIndex >= _steps.Count - 1;
            if (onLastStep)
            {
                if (CanFinish && FinishCommand != null && FinishCommand.CanExecute(null))
                    FinishCommand.Execute(null);
            }
            else
            {
                CurrentIndex++;
            }
        }

        private void DoCancel()
        {
            if (CancelCommand != null && CancelCommand.CanExecute(null))
                CancelCommand.Execute(null);
        }

        #endregion

        #region Rendering

        private void Refresh()
        {
            if (!IsLoaded || StepHost == null || _steps.Count == 0)
                return;

            SyncSteps();

            int clamped = Math.Max(0, Math.Min(CurrentIndex, _steps.Count - 1));
            if (clamped != CurrentIndex)
            {
                CurrentIndex = clamped; // re-enters Refresh via OnNavPropertyChanged
                return;
            }

            _maxReached = Math.Max(_maxReached, CurrentIndex);

            for (int i = 0; i < _steps.Count; i++)
                _steps[i].Visibility = i == CurrentIndex ? Visibility.Visible : Visibility.Collapsed;

            BuildHeader();

            bool onLastStep = CurrentIndex >= _steps.Count - 1;
            WizardStep step = ActiveStep;

            BackButton.Visibility = CurrentIndex == 0 ? Visibility.Collapsed : Visibility.Visible;
            BackButton.Label = BackLabel;

            NextButton.Label = onLastStep ? FinishLabel : NextLabel;
            NextButton.IsEnabled = step != null && step.IsValid && (!onLastStep || CanFinish);

            CancelButton.Visibility = CancelCommand != null ? Visibility.Visible : Visibility.Collapsed;
            CancelButton.Label = CancelLabel;
        }

        private void EnsureBrushes()
        {
            if (_accentBrush != null)
                return;

            _accentBrush = (Brush)FindResource("AccentBrush");
            _idleBrush = (Brush)FindResource("LightTransparentBackgroundBrush");
            _markerFillBrush = (Brush)FindResource("PrimaryBrush");
            _lightTextBrush = (Brush)FindResource("LightAccentBrush");
        }

        /// <summary>
        /// Rebuilds the milestone strip: one equal-width column per step, each with a square marker
        /// (step number, or a check once passed) over a label, joined by connector bars. Completed =
        /// filled accent, current = accent outline, upcoming = dim outline.
        /// </summary>
        private void BuildHeader()
        {
            EnsureBrushes();

            HeaderHost.Children.Clear();
            HeaderHost.ColumnDefinitions.Clear();

            for (int i = 0; i < _steps.Count; i++)
                HeaderHost.ColumnDefinitions.Add(new ColumnDefinition());

            for (int i = 0; i < _steps.Count; i++)
            {
                FrameworkElement cell = BuildHeaderCell(i);
                Grid.SetColumn(cell, i);
                HeaderHost.Children.Add(cell);
            }
        }

        private FrameworkElement BuildHeaderCell(int index)
        {
            bool completed = index < CurrentIndex;
            bool current = index == CurrentIndex;
            bool clickable = AllowStepSelection && index != CurrentIndex && index <= _maxReached;

            var cell = new Grid();
            cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cell.ColumnDefinitions.Add(new ColumnDefinition());
            cell.ColumnDefinitions.Add(new ColumnDefinition());

            // Connector bars sit at the marker's vertical centre. A segment is "reached" (accent) once
            // the step it leads toward is the current step or already passed.
            if (index > 0)
                cell.Children.Add(MakeConnector(0, index <= CurrentIndex));
            if (index < _steps.Count - 1)
                cell.Children.Add(MakeConnector(1, index < CurrentIndex));

            var marker = new Border
            {
                Width = 24,
                Height = 24,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                BorderThickness = new Thickness(current ? 2 : 1),
                Background = completed ? _accentBrush : _markerFillBrush,
                BorderBrush = (completed || current) ? _accentBrush : _idleBrush
            };
            Grid.SetRow(marker, 0);
            Grid.SetColumnSpan(marker, 2);

            var glyph = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontFamily = new FontFamily("Montserrat"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = current ? _accentBrush : _lightTextBrush,
                Opacity = (completed || current) ? 1.0 : 0.45
            };
            if (completed)
            {
                glyph.Text = "\uE73E"; // Segoe MDL2 check glyph, same as the app's CheckBox style
                glyph.FontFamily = new FontFamily("Segoe MDL2 Assets");
                glyph.FontSize = 10;
            }
            else
            {
                glyph.Text = (index + 1).ToString();
            }
            marker.Child = glyph;
            cell.Children.Add(marker);

            var label = new TextBlock
            {
                Text = (_steps[index].Header ?? string.Empty).ToUpperInvariant(),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 6, 2, 0),
                FontFamily = new FontFamily("Montserrat"),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = _lightTextBrush,
                Opacity = current ? 1.0 : 0.5
            };
            Grid.SetRow(label, 1);
            Grid.SetColumnSpan(label, 2);
            cell.Children.Add(label);

            if (clickable)
            {
                int target = index;
                cell.Cursor = Cursors.Hand;
                cell.MouseLeftButtonUp += (s, e) => CurrentIndex = target;
            }

            return cell;
        }

        private Rectangle MakeConnector(int column, bool reached)
        {
            var bar = new Rectangle
            {
                Height = 2,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 11, 0, 0),
                Fill = reached ? _accentBrush : _idleBrush
            };
            Grid.SetRow(bar, 0);
            Grid.SetColumn(bar, column);
            return bar;
        }

        #endregion
    }
}
