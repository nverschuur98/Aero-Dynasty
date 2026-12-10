using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>
    /// Interaction logic for ComboInput.xaml
    /// </summary>
    public partial class ComboInput : UserControl
    {
        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(
                nameof(Label),
                typeof(string),
                typeof(ComboInput),
                new PropertyMetadata(null));

        public static readonly DependencyProperty ItemSourceProperty =
            DependencyProperty.Register(
                nameof(ItemSource),
                typeof(IEnumerable),
                typeof(ComboInput),
                new PropertyMetadata(null, OnItemSourceChanged));

        public static readonly DependencyProperty SelectedValueProperty =
            DependencyProperty.Register(
                nameof(SelectedValue),
                typeof(string),
                typeof(ComboInput),
                new FrameworkPropertyMetadata(
                    null,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public static readonly DependencyProperty SelectedItemProperty =
            DependencyProperty.Register(
                nameof(SelectedItem),
                typeof(object),
                typeof(ComboInput),
                new FrameworkPropertyMetadata(
                    null,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public static readonly DependencyProperty DisplayMemberPathProperty =
            DependencyProperty.Register(
                nameof(DisplayMemberPath),
                typeof(string),
                typeof(ComboInput),
                new PropertyMetadata(null, OnDisplayMemberPathChanged));

        /// <summary>
        /// True (the default): typing searches the list. False: a plain dropdown that takes no typing,
        /// for short lists of fixed choices.
        /// </summary>
        public static readonly DependencyProperty IsSearchableProperty =
            DependencyProperty.Register(
                nameof(IsSearchable),
                typeof(bool),
                typeof(ComboInput),
                new PropertyMetadata(true));

        public bool IsSearchable
        {
            get { return (bool)GetValue(IsSearchableProperty); }
            set { SetValue(IsSearchableProperty, value); }
        }

        public string Label
        {
            get { return (string)GetValue(LabelProperty); }
            set { SetValue(LabelProperty, value); }
        }

        public IEnumerable ItemSource
        {
            get { return (IEnumerable)GetValue(ItemSourceProperty); }
            set { SetValue(ItemSourceProperty, value); }
        }

        public string SelectedValue
        {
            get { return (string)GetValue(SelectedValueProperty); }
            set { SetValue(SelectedValueProperty, value); }
        }

        public string SelectedItem
        {
            get { return (string)GetValue(SelectedItemProperty); }
            set { SetValue(SelectedItemProperty, value); }
        }

        public string DisplayMemberPath
        {
            get { return (string)GetValue(DisplayMemberPathProperty); }
            set { SetValue(DisplayMemberPathProperty, value); }
        }

        // Cache of resolved PropertyInfo chains for a given (item type, dotted DisplayMemberPath),
        // so filtering a large list on every keystroke doesn't repeat reflection lookups per item.
        private static readonly Dictionary<(Type, string), PropertyInfo[]> _displayPathCache = new Dictionary<(Type, string), PropertyInfo[]>();

        // Guards against Text reassignments we make ourselves (snapping back to the selected item's
        // display text on close) re-triggering the typed-search handling.
        private bool _suppressTextChanged;

        // True once the user has moved the selection with Up/Down while the dropdown is open, so
        // Enter should trust the ComboBox's own current selection rather than override it. Reset
        // whenever the search text changes or the dropdown reopens, since either invalidates it.
        private bool _navigatedWithArrowKeys;

        // The actual editable TextBox inside the template - located once via FindName, since typed
        // events routed through the ComboBox can report an inner element of the TextBox's own
        // template as their source rather than the TextBox itself.
        private TextBox _editableTextBox;

        // A view over ItemSource that belongs only to this ComboInput instance. WPF caches one
        // shared default view per source collection (CollectionViewSource.GetDefaultView) - if two
        // ComboInputs are bound to the same source list (e.g. an "Origin Country" and "Destination
        // Country" box both bound to one shared Countries collection), binding InputComboBox's
        // ItemsSource straight to that source would mean they share that ONE view's Filter too.
        // Typing a search filter in one box then silently filters the OTHER box's items as well,
        // and WPF's Selector clears a SelectedItem the instant its item drops out of the view - so
        // picking a value in one box and then typing in the next made the first box's selection
        // vanish. Wrapping ItemSource in a private view here isolates filtering per box regardless
        // of how many boxes share the same underlying source collection.
        private ICollectionView _ownedView;

        public ComboInput()
        {
            InitializeComponent();

            InputComboBox.Loaded += InputComboBox_Loaded;
            InputComboBox.DropDownOpened += InputComboBox_DropDownOpened;
            InputComboBox.DropDownClosed += InputComboBox_DropDownClosed;
            InputComboBox.SelectionChanged += InputComboBox_SelectionChanged;
            InputComboBox.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(InputComboBox_TextChanged));

            // Subscribed on the UserControl itself (an ancestor of InputComboBox), not on InputComboBox.
            // Preview (tunneling) events run class handlers before instance handlers at the SAME element,
            // and ComboBox's own class handler is what processes Up/Down/Enter - so a handler attached
            // directly to InputComboBox would always run too late to intercept them. Attaching higher up
            // the tree means this handler fires first, while the event is still tunneling down to it.
            PreviewKeyDown += ComboInput_PreviewKeyDown;

            // Up here for the same reason: on the first click ComboBox's own class handler focuses the
            // field and marks the event handled, so a handler on the TextBox never saw that click.
            PreviewMouseLeftButtonDown += ComboInput_PreviewMouseLeftButtonDown;
        }

        private static void OnItemSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ComboInput comboInput)
                comboInput.RebuildOwnedView(e.NewValue as IEnumerable);
        }

        // Set on the inner box from here, not by a XAML binding: a binding can be applied after
        // SelectedItem's, and WPF does not rewrite the selection text when the path arrives late, which
        // left the item's class name in the box.
        private static void OnDisplayMemberPathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ComboInput comboInput)
            {
                comboInput.InputComboBox.DisplayMemberPath = e.NewValue as string ?? string.Empty;
                comboInput.SyncSelectionText();
            }
        }

        /// <summary>
        /// Writes the selected item's display text into the box, without that counting as typed search text.
        /// </summary>
        private void SyncSelectionText()
        {
            string selectedText = GetDisplayValue(InputComboBox.SelectedItem, DisplayMemberPath)?.ToString() ?? string.Empty;

            if (InputComboBox.Text == selectedText)
                return;

            bool wasSuppressed = _suppressTextChanged;
            _suppressTextChanged = true;
            InputComboBox.Text = selectedText;
            _suppressTextChanged = wasSuppressed;
        }

        /// <summary>
        /// (Re)builds this instance's private view around the newly-bound ItemSource and points
        /// InputComboBox at it, instead of at ItemSource directly - see the _ownedView field comment
        /// for why. Also clears a selection that isn't present in the new source (e.g. a cascading
        /// filter elsewhere - like Origin Country narrowing Origin Airport - swapped in a different
        /// list) instead of leaving it displayed against the wrong list.
        /// </summary>
        private void RebuildOwnedView(IEnumerable newSource)
        {
            object selected = InputComboBox.SelectedItem;

            // Built from a materialized snapshot (never CollectionViewSource.GetDefaultView or
            // CollectionViewSource.Source) specifically because newSource here is very often already
            // an ICollectionView itself (e.g. EditRouteViewModel's Countries/OriginAirports/
            // DestinationAirports) - both of those APIs hand back an existing ICollectionView as-is
            // instead of wrapping it, which would silently defeat the whole point of a private view.
            // A fresh ListCollectionView over a snapshot list is guaranteed to be a new instance every
            // time. The snapshot goes stale only if newSource mutates in place without ItemSource ever
            // being reassigned - not how this codebase's cascading filters work today (they always
            // build a new filtered list/view and reassign the bound property).
            _ownedView = newSource != null ? new ListCollectionView(newSource.Cast<object>().ToList()) : null;
            InputComboBox.ItemsSource = _ownedView;

            if (selected == null)
                return;

            bool stillPresent = newSource != null && newSource.Cast<object>().Contains(selected);

            if (!stillPresent)
                InputComboBox.SelectedItem = null;
        }

        private void InputComboBox_Loaded(object sender, RoutedEventArgs e)
        {
            // Every binding is in by now, whatever order they arrived in
            if (InputComboBox.SelectedItem != null)
                SyncSelectionText();

            if (_editableTextBox != null)
                return;

            InputComboBox.ApplyTemplate();
            _editableTextBox = InputComboBox.Template.FindName("PART_EditableTextBox", InputComboBox) as TextBox;

            if (_editableTextBox != null)
            {
                _editableTextBox.IsReadOnly = !IsSearchable;

                if (!IsSearchable)
                {
                    // WPF still selects the text when the box gets focus back: keep that invisible
                    _editableTextBox.SelectionOpacity = 0;
                    _editableTextBox.Cursor = Cursors.Hand;
                }
                _editableTextBox.PreviewMouseLeftButtonDown += EditableTextBox_PreviewMouseLeftButtonDown;
                _editableTextBox.PreviewTextInput += EditableTextBox_PreviewTextInput;
            }
        }

        /// <summary>
        /// Inserts typed text ourselves and marks the event Handled, instead of letting the TextBox's
        /// own default input handling run. Deferring the dropdown's open (see below/the click handler)
        /// was meant to stop it from re-triggering WPF's "select all text on focus" mid-keystroke, but
        /// that didn't fully hold up in practice - typing into an empty box could still end up with the
        /// just-typed character selected, so the very next keystroke overwrote it instead of appending
        /// after it (typing "London" produced "ondon"). Taking over insertion entirely sidesteps
        /// whatever WPF-internal mechanism was doing that, regardless of its exact trigger: we read the
        /// current selection ourselves, replace exactly that range with the typed text, and place the
        /// caret right after it - the same effective outcome, but with no dependence on the framework's
        /// own default handling ever running.
        /// </summary>
        private void EditableTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // This handler writes the text itself, so IsReadOnly alone would not stop it
            if (!IsSearchable || string.IsNullOrEmpty(e.Text))
                return;

            int selectionStart = _editableTextBox.SelectionStart;
            int selectionLength = _editableTextBox.SelectionLength;
            string currentText = _editableTextBox.Text;

            string newText = currentText.Remove(selectionStart, selectionLength).Insert(selectionStart, e.Text);

            _editableTextBox.Text = newText;
            _editableTextBox.CaretIndex = selectionStart + e.Text.Length;
            _editableTextBox.SelectionLength = 0;

            e.Handled = true;
        }

        private void EditableTextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // WPF's editable ComboBox selects all text whenever its TextBox gains focus - convenient
            // for "click once, type to replace", but it also fires on every subsequent click, making
            // it impossible to click into a specific spot to edit. Only let that default behavior
            // happen on the click that actually brings focus in; once focused, click normally.
            if (!_editableTextBox.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                _editableTextBox.Focus();

                int caretIndex = _editableTextBox.GetCharacterIndexFromPoint(e.GetPosition(_editableTextBox), true);
                _editableTextBox.CaretIndex = caretIndex;
            }

            // Opening the dropdown here (a genuine user click), unconditionally on every click - not
            // just the one that brings focus in, otherwise a box that already has keyboard focus (e.g.
            // one WPF silently re-homed focus to, or one the user tabbed through and back to) would
            // never respond to a click at all. Not tied to GotFocus either: GotFocus also fires when
            // WPF re-homes focus on its own (e.g. after navigating from a list, once the
            // previously-focused row is removed from the visual tree, focus auto-transfers to the
            // first focusable control in the new page), which popped this dropdown open before the
            // user had done anything.
            //
            // Deferred (not set synchronously above) - doing it in the same tick as Focus()/CaretIndex
            // raced with both: it could eat the very next keystroke (opening a Popup mid-focus-
            // transition competed with the TextBox for where that keystroke landed), and since only
            // one ComboBox's dropdown can be open at a time, it could also force-close a *different*
            // ComboInput's still-open dropdown before that box's in-progress typed search was ever
            // committed to a selection - snapping its text back to its last real selection, which
            // looked like that other box getting "reset" for no reason. Running this after the current
            // click has fully finished (focus already settled) avoids both.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => InputComboBox.IsDropDownOpen = true));
        }

        // A click on the closed field opens the list, the first one included
        private void ComboInput_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Only the field itself: clicks on the list's items pass through here too
            bool isOnField = _editableTextBox != null && e.OriginalSource is Visual source
                && (source == _editableTextBox || _editableTextBox.IsAncestorOf(source));

            if (!isOnField || InputComboBox.IsDropDownOpen)
                return;

            // Without search there is nothing to focus or select, so ComboBox never gets the click.
            // With search it goes on, and the selected text is replaced by what is typed.
            if (!IsSearchable)
                e.Handled = true;

            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => InputComboBox.IsDropDownOpen = true));
        }

        private void ComboInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down)
            {
                _navigatedWithArrowKeys = true;

                // Arrow-key navigation is about to move SelectedItem, which - being editable - syncs
                // Text to the newly highlighted item's full display value. Left alone, that Text
                // change would re-run the filter against that full name and hide every other match,
                // including the one being arrowed toward. Suppress just that one reaction, then let it
                // re-arm once this keypress has fully finished routing (SelectedItem change, Text sync,
                // and the resulting TextChanged all happen after this handler returns).
                _suppressTextChanged = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => _suppressTextChanged = false));
                return;
            }

            if (e.Key != Key.Enter || !InputComboBox.IsDropDownOpen)
                return;

            // Plain typing (no arrow-key navigation) never changes SelectedItem on its own - only
            // filters which items are shown - so without this, Enter would just confirm whatever was
            // selected before the user started typing. Select the top filtered match instead.
            if (!_navigatedWithArrowKeys)
            {
                object firstMatch = GetSourceView()?.Cast<object>().FirstOrDefault();

                if (firstMatch != null)
                    InputComboBox.SelectedItem = firstMatch;
            }

            InputComboBox.IsDropDownOpen = false;
            e.Handled = true;
        }

        private void InputComboBox_DropDownOpened(object sender, EventArgs e)
        {
            _navigatedWithArrowKeys = false;
        }

        /// <summary>
        /// Selecting an item - by mouse click, not just arrow keys - triggers WPF's own built-in
        /// SelectedItem-to-Text sync for this editable ComboBox, which fires TextChanged just like
        /// real typing would. Without this, InputComboBox_TextChanged would reapply a substring filter
        /// narrowed to whatever text was just synced in, right as the ComboBox is trying to commit
        /// that same selection and close - a race that could make a freshly-clicked item's selection
        /// not stick (most visible on lists with a non-null default, like Departure Day/Time always
        /// snapping back to their first entry no matter what was clicked). Same suppress-then-release
        /// pattern already used for arrow-key navigation, just triggered by any selection change.
        /// </summary>
        private void InputComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _suppressTextChanged = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => _suppressTextChanged = false));
        }

        private void InputComboBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressTextChanged)
                return;

            // Deferred, same reasoning as the click handler's deferred open: opening the popup
            // synchronously, in the same tick as the keystroke that's still being processed, can
            // hand focus back to the TextBox as part of that - which re-triggers WPF's default
            // "select all text on focus" behavior for an editable ComboBox. That selected THIS
            // keystroke's own just-typed character, so the very next keystroke overwrote it instead
            // of appending after it. Running this once the current keystroke has fully finished
            // routing avoids the race, just like the click handler already does.
            if (!InputComboBox.IsDropDownOpen)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => InputComboBox.IsDropDownOpen = true));

            _navigatedWithArrowKeys = false;

            string searchText = InputComboBox.Text;
            ICollectionView view = GetSourceView();

            // No "base" filter to compose with any more - _ownedView is a private snapshot (see its
            // field comment) that nothing else ever sets a Filter on, unlike the old shared-view
            // world this originally composed against. That old composition scheme had a real bug:
            // since opening the dropdown is deferred (see below), DropDownOpened's old "snapshot the
            // current filter as the base" logic could fire *after* a keystroke had already narrowed
            // the filter, permanently adopting that narrowed predicate as the "base" for every filter
            // computed afterward - which is why clearing the text back to empty stopped showing the
            // full list again (the stale narrow "base" stayed layered under it forever).
            if (view != null)
                view.Filter = item => MatchesSearchText(item, searchText);

            // Backspacing/deleting the text back to empty should clear the selection, not leave the
            // old one in place - otherwise DropDownClosed's snap-back below would just restore the
            // old text as soon as focus left, making it look like the box can't be cleared at all.
            if (string.IsNullOrEmpty(searchText) && InputComboBox.SelectedItem != null)
                InputComboBox.SelectedItem = null;
        }

        private void InputComboBox_DropDownClosed(object sender, EventArgs e)
        {
            // Clear the text filter so the next time the dropdown opens it shows the full list again
            // rather than staying narrowed down to whatever was last typed.
            ICollectionView view = GetSourceView();

            if (view != null)
                view.Filter = null;

            // If nothing was picked while searching, the typed text may not match the actual
            // selection anymore - snap it back instead of leaving mismatched text on screen.
            SyncSelectionText();
        }

        /// <summary>
        /// Returns this instance's own private view (see the _ownedView field comment) - filtering
        /// goes through it, never through a view shared with any other ComboInput.
        /// </summary>
        private ICollectionView GetSourceView()
        {
            return _ownedView;
        }

        private bool MatchesSearchText(object item, string searchText)
        {
            if (string.IsNullOrEmpty(searchText))
                return true;

            string text = GetDisplayValue(item, DisplayMemberPath)?.ToString() ?? string.Empty;

            return text.IndexOf(searchText, StringComparison.InvariantCultureIgnoreCase) >= 0;
        }

        /// <summary>
        /// Resolves the value a bound item displays as, following a (possibly dotted) DisplayMemberPath
        /// the same way WPF's own DisplayMemberPath does. Falls back to the item itself when no path is set.
        /// </summary>
        private static object GetDisplayValue(object item, string path)
        {
            if (item == null)
                return null;

            if (string.IsNullOrEmpty(path))
                return item;

            Type itemType = item.GetType();
            (Type, string) key = (itemType, path);

            if (!_displayPathCache.TryGetValue(key, out PropertyInfo[] properties))
            {
                string[] segments = path.Split('.');
                properties = new PropertyInfo[segments.Length];
                Type currentType = itemType;

                for (int i = 0; i < segments.Length; i++)
                {
                    PropertyInfo property = currentType?.GetProperty(segments[i]);
                    properties[i] = property;
                    currentType = property?.PropertyType;
                }

                _displayPathCache[key] = properties;
            }

            object current = item;

            foreach (PropertyInfo property in properties)
            {
                if (current == null || property == null)
                    return null;

                current = property.GetValue(current);
            }

            return current;
        }
    }
}
