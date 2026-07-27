using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace MethodJumper
{
    /// <summary>
    /// WPF popup for the Error List. Same interaction model as <see cref="MethodListWindow"/>:
    /// keyboard-ready on open, Enter/double-click confirms and closes, focus loss or an
    /// outside click auto-closes.
    /// Adds level toggles (Error/Warning/Message) and a "this file / all files" scope toggle.
    /// </summary>
    public partial class ErrorListWindow : Window
    {
        private readonly List<ErrorInfo> _allErrors;
        private readonly string _currentFile;
        private readonly OutsideClickWatcher _outsideClick;
        private bool _closing;
        private bool _ready;

        public ErrorInfo SelectedError { get; private set; }

        /// <summary>Set when the user pressed another MethodJumper shortcut to swap popups.</summary>
        internal JumperTarget SwitchRequest { get; private set; } = JumperTarget.None;

        public ErrorListWindow(List<ErrorInfo> errors, string currentFile)
        {
            InitializeComponent();
            _allErrors = errors ?? new List<ErrorInfo>();
            _currentFile = currentFile ?? string.Empty;

            // Populate the list BEFORE the window is shown (same as MethodListWindow).
            // Setting ItemsSource during the Loaded event forces a re-layout while the
            // window is mid-show, which hangs the synchronous layout pass.
            _ready = true;
            ApplyFilter();

            Loaded += (s, e) => FilterBox.Focus();

            _outsideClick = OutsideClickWatcher.Attach(this, CloseSafely);
        }

        /// <summary>Rebuilds the visible list from toggles + filter text.</summary>
        private void ApplyFilter()
        {
            if (!_ready)
                return;

            bool showErrors = ErrorsToggle.IsChecked == true;
            bool showWarnings = WarningsToggle.IsChecked == true;
            bool showMessages = MessagesToggle.IsChecked == true;
            bool allFiles = AllFilesToggle.IsChecked == true;
            string keyword = FilterBox.Text?.Trim() ?? string.Empty;

            IEnumerable<ErrorInfo> query = _allErrors;

            if (!allFiles && !string.IsNullOrEmpty(_currentFile))
            {
                query = query.Where(x =>
                    string.Equals(x.FileName, _currentFile, StringComparison.OrdinalIgnoreCase));
            }

            query = query.Where(x =>
                (showErrors && x.Level == "Error") ||
                (showWarnings && x.Level == "Warning") ||
                (showMessages && x.Level == "Message"));

            if (keyword.Length > 0)
            {
                query = query.Where(x =>
                    (x.Description?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (x.FileNameShort?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            // Errors first, then by file, then by line.
            var result = query
                .OrderBy(x => LevelRank(x.Level))
                .ThenBy(x => x.FileNameShort, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Line)
                .ToList();

            ErrorListBox.ItemsSource = result;
            ErrorListBox.SelectedIndex = result.Count > 0 ? 0 : -1;
            EmptyText.Visibility = result.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            HeaderText.Text = allFiles
                ? "Error List — All files (" + result.Count + ")"
                : "Error List — Current file (" + result.Count + ")";
        }

        private static int LevelRank(string level)
        {
            switch (level)
            {
                case "Error": return 0;
                case "Warning": return 1;
                default: return 2;
            }
        }

        private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

        private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => ApplyFilter();

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Another MethodJumper shortcut pressed while this popup is open: swap popups.
            var target = JumperPopups.DetectSwitch(e);
            if (target != JumperTarget.None)
            {
                SwitchRequest = target;
                e.Handled = true;
                CloseSafely();
                return;
            }

            switch (e.Key)
            {
                case Key.Down:
                    MoveSelection(1);
                    e.Handled = true;
                    break;
                case Key.Up:
                    MoveSelection(-1);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    ConfirmSelection();
                    e.Handled = true;
                    break;
                case Key.Escape:
                    CloseSafely();
                    e.Handled = true;
                    break;
            }
        }

        private void MoveSelection(int delta)
        {
            int count = ErrorListBox.Items.Count;
            if (count == 0)
                return;

            int index = ErrorListBox.SelectedIndex + delta;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;

            ErrorListBox.SelectedIndex = index;
            ErrorListBox.ScrollIntoView(ErrorListBox.SelectedItem);
        }

        private void ConfirmSelection()
        {
            if (ErrorListBox.SelectedItem is ErrorInfo error)
            {
                SelectedError = error;
                _closing = true;
                DialogResult = true;
                Close();
            }
        }

        private void ErrorListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e) => ConfirmSelection();

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // DragMove runs its own modal move loop and needs the mouse, so hand the
            // outside-click capture over for the duration of the drag.
            _outsideClick.Suspend();
            DragMove();
            _outsideClick.Resume();
        }

        private void Window_Deactivated(object sender, EventArgs e) => CloseSafely();

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            _closing = true;
            base.OnClosing(e);
        }

        private void CloseSafely()
        {
            if (_closing)
                return;
            _closing = true;
            Close();
        }
    }
}
