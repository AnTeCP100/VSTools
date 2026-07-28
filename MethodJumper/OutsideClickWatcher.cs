using System;
using System.Windows;
using System.Windows.Input;

namespace MethodJumper
{
    /// <summary>
    /// Closes a popup when the user clicks anywhere outside it.
    ///
    /// The popups are shown with <c>ShowDialog()</c> (modal) so they reliably own the keyboard
    /// inside Visual Studio. A modal window disables its owner, so clicks on the VS shell never
    /// reach the popup and <c>Deactivated</c> never fires. Taking a sub-tree mouse capture makes
    /// Win32 route every mouse click on the VS UI thread to the popup instead, so the popup can
    /// see that a click landed outside its bounds and close itself.
    ///
    /// The dismissing click is swallowed (not forwarded to VS), which matches how context menus
    /// and combo box drop-downs behave.
    /// </summary>
    internal sealed class OutsideClickWatcher
    {
        private readonly Window _window;
        private readonly Action _close;
        private bool _stopped;

        private OutsideClickWatcher(Window window, Action close)
        {
            _window = window;
            _close = close;

            _window.Loaded += OnLoaded;
            _window.Closed += OnClosed;
            _window.PreviewMouseDown += OnPreviewMouseDown;
            _window.LostMouseCapture += OnLostMouseCapture;
        }

        /// <summary>Starts watching. <paramref name="close"/> runs when a click lands outside the window.</summary>
        public static OutsideClickWatcher Attach(Window window, Action close)
        {
            return new OutsideClickWatcher(window, close);
        }

        /// <summary>
        /// Gives up the capture for the duration of a blocking operation that needs the mouse
        /// itself (currently <c>DragMove</c>). Pair with <see cref="Resume"/>.
        /// </summary>
        public void Suspend()
        {
            if (Mouse.Captured == _window)
                Mouse.Capture(null);
        }

        /// <summary>
        /// Takes the capture back after <see cref="Suspend"/>. If the move loop has not released
        /// the mouse yet this is a no-op — <see cref="OnLostMouseCapture"/> picks it up instead.
        /// </summary>
        public void Resume() => Recapture();

        private void OnLoaded(object sender, RoutedEventArgs e) => Recapture();

        private void OnClosed(object sender, EventArgs e)
        {
            _stopped = true;
            if (Mouse.Captured == _window)
                Mouse.Capture(null);
        }

        private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_stopped)
                return;

            // With a sub-tree capture, clicks outside the window still arrive here; their
            // position relative to the window falls outside its bounds.
            Point p = e.GetPosition(_window);
            bool inside = p.X >= 0 && p.Y >= 0 && p.X <= _window.ActualWidth && p.Y <= _window.ActualHeight;
            if (inside)
                return;

            e.Handled = true;
            _close();
        }

        private void OnLostMouseCapture(object sender, MouseEventArgs e)
        {
            // A child element may grab the capture for itself (text selection, scrollbar drag).
            // That is fine while it lasts; take the capture back once it is released, otherwise
            // the next outside click would go unnoticed.
            // Mouse.Captured is already updated here, so a non-null value means a child just
            // took over; only a full release (null) needs us to step back in. Re-capturing
            // synchronously is what WPF's own Popup does in this handler.
            if (_stopped || Mouse.Captured != null)
                return;

            Recapture();
        }

        private void Recapture()
        {
            if (_stopped || !_window.IsLoaded || Mouse.Captured != null)
                return;

            Mouse.Capture(_window, CaptureMode.SubTree);
        }
    }
}
