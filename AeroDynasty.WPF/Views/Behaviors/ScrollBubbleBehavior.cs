using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Behaviors
{
    /// <summary>
    /// Attached behavior fixing two well-known WPF nested-scrolling quirks on DataGrid/ListView:
    /// (1) a DataGrid/ListView's internal ScrollViewer marks every MouseWheel event Handled even when
    /// it has no room left to scroll in that direction (or has already reached that edge), silently
    /// swallowing the wheel instead of letting it bubble up to scroll the page underneath - fixed by
    /// checking the internal ScrollViewer's offset/scrollable-range in a PreviewMouseWheel handler
    /// (which runs before the internal ScrollViewer's own bubbling handler) and re-raising the event
    /// on the parent when there's nowhere left to scroll.
    /// (2) WPF has no built-in event for a mouse's horizontal tilt-wheel at all (only the vertical
    /// wheel is exposed via MouseWheel/PreviewMouseWheel) - fixed via a raw WM_MOUSEHWHEEL window
    /// message hook, forwarded to whichever registered element is currently under the cursor.
    /// Set ScrollBubbleBehavior.IsEnabled="True" on a DataGrid or ListView to opt in.
    /// </summary>
    public static class ScrollBubbleBehavior
    {
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached(
                "IsEnabled",
                typeof(bool),
                typeof(ScrollBubbleBehavior),
                new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
        public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

        private const int WM_MOUSEHWHEEL = 0x020E;
        private const double HorizontalWheelStep = 40;

        // Elements with the behavior enabled, grouped by the window hosting them - one raw message
        // hook per window, shared by every registered element in it.
        private static readonly Dictionary<HwndSource, List<FrameworkElement>> _registered =
            new Dictionary<HwndSource, List<FrameworkElement>>();

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is FrameworkElement element))
                return;

            if ((bool)e.NewValue)
            {
                element.PreviewMouseWheel += Element_PreviewMouseWheel;
                element.Loaded += Element_Loaded;
                element.Unloaded += Element_Unloaded;
            }
            else
            {
                element.PreviewMouseWheel -= Element_PreviewMouseWheel;
                element.Loaded -= Element_Loaded;
                element.Unloaded -= Element_Unloaded;
                Element_Unloaded(element, null);
            }
        }

        // --- Vertical wheel: bubble to the parent once the internal ScrollViewer has nowhere left to scroll ---

        private static void Element_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!(sender is FrameworkElement element))
                return;

            ScrollViewer scrollViewer = FindDescendantScrollViewer(element);
            if (scrollViewer == null)
                return;

            bool scrollingUp = e.Delta > 0;
            bool canScroll = scrollingUp
                ? scrollViewer.VerticalOffset > 0
                : scrollViewer.VerticalOffset < scrollViewer.ScrollableHeight;

            if (canScroll)
                return;

            e.Handled = true;

            if (VisualTreeHelper.GetParent(element) is UIElement parent)
            {
                parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
                {
                    RoutedEvent = UIElement.MouseWheelEvent
                });
            }
        }

        private static ScrollViewer FindDescendantScrollViewer(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);

                if (child is ScrollViewer scrollViewer)
                    return scrollViewer;

                ScrollViewer found = FindDescendantScrollViewer(child);
                if (found != null)
                    return found;
            }

            return null;
        }

        // --- Horizontal tilt-wheel: WPF exposes no event for this, so hook the raw window message ---

        private static void Element_Loaded(object sender, RoutedEventArgs e)
        {
            var element = (FrameworkElement)sender;

            if (!(PresentationSource.FromVisual(element) is HwndSource source))
                return;

            if (!_registered.TryGetValue(source, out List<FrameworkElement> elements))
            {
                elements = new List<FrameworkElement>();
                _registered[source] = elements;
                source.AddHook(WndProc);
            }

            if (!elements.Contains(element))
                elements.Add(element);
        }

        private static void Element_Unloaded(object sender, RoutedEventArgs e)
        {
            var element = (FrameworkElement)sender;

            HwndSource emptiedSource = null;

            foreach (KeyValuePair<HwndSource, List<FrameworkElement>> pair in _registered)
            {
                if (pair.Value.Remove(element) && pair.Value.Count == 0)
                {
                    emptiedSource = pair.Key;
                    break;
                }
            }

            if (emptiedSource != null)
            {
                emptiedSource.RemoveHook(WndProc);
                _registered.Remove(emptiedSource);
            }
        }

        private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_MOUSEHWHEEL)
                return IntPtr.Zero;

            if (!(HwndSource.FromHwnd(hwnd) is HwndSource source) || !_registered.TryGetValue(source, out List<FrameworkElement> elements))
                return IntPtr.Zero;

            foreach (FrameworkElement element in elements)
            {
                // IsMouseOver is WPF's own hit-test result, so it's already DPI/transform-correct -
                // no need to translate the message's raw screen-pixel coordinates ourselves.
                if (!element.IsVisible || !element.IsMouseOver)
                    continue;

                ScrollViewer scrollViewer = FindDescendantScrollViewer(element);
                if (scrollViewer == null || scrollViewer.ScrollableWidth <= 0)
                    continue;

                long wParamValue = wParam.ToInt64();
                short tiltDelta = unchecked((short)((wParamValue >> 16) & 0xFFFF));
                double step = tiltDelta > 0 ? HorizontalWheelStep : -HorizontalWheelStep;
                double offset = Math.Max(0, Math.Min(scrollViewer.HorizontalOffset + step, scrollViewer.ScrollableWidth));

                scrollViewer.ScrollToHorizontalOffset(offset);
                handled = true;
                break;
            }

            return IntPtr.Zero;
        }
    }
}
