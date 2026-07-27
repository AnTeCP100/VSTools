using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace MethodJumper
{
    /// <summary>
    /// WPF popup window. Solves two pain points:
    /// 1. Keyboard-ready on open (no Tab needed): focus is on the filter box, and
    ///    Up/Down/Enter/Esc are intercepted at the window level.
    /// 2. Auto-close after selection: Enter/double-click confirms and closes;
    ///    losing focus (Deactivated) or a click outside the window also closes it.
    /// </summary>
    public partial class MethodListWindow : Window
    {
        private readonly List<MethodInfo> _allMembers;
        private readonly OutsideClickWatcher _outsideClick;
        private bool _closing;
        private bool _ready;

        public MethodInfo SelectedMember { get; private set; }

        /// <summary>Set when the user pressed another MethodJumper shortcut to swap popups.</summary>
        internal JumperTarget SwitchRequest { get; private set; } = JumperTarget.None;

        public MethodListWindow(List<MethodInfo> members)
        {
            InitializeComponent();
            _allMembers = members ?? new List<MethodInfo>();

            // Build the list before showing (avoids a re-layout during the show pass).
            _ready = true;
            ApplyView();

            Loaded += (s, e) => FilterBox.Focus(); // type to filter immediately; arrows still navigate

            _outsideClick = OutsideClickWatcher.Attach(this, CloseSafely);
        }

        /// <summary>Rebuilds the visible list from the current sort choice + filter text.</summary>
        private void ApplyView()
        {
            if (!_ready)
                return;

            string keyword = FilterBox.Text?.Trim() ?? string.Empty;

            IEnumerable<MethodInfo> query = _allMembers;
            if (keyword.Length > 0)
                query = query.Where(m => m.Name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0);

            bool byLine = SortByLineRadio.IsChecked == true;
            query = byLine
                ? query.OrderBy(m => m.Line).ThenBy(m => m.Name, System.StringComparer.OrdinalIgnoreCase)
                : query.OrderBy(m => m.Name, System.StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Line);

            var result = query.ToList();
            MemberListBox.ItemsSource = result;
            MemberListBox.SelectedIndex = result.Count > 0 ? 0 : -1;
            EmptyText.Visibility = result.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Sort_Changed(object sender, RoutedEventArgs e)
        {
            ApplyView();
            if (_ready && IsLoaded)
                FilterBox.Focus(); // keep the type-to-filter flow after clicking a sort option
        }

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
                case Key.Tab:
                    // Repurposed from WPF focus traversal: there is nothing worth tabbing to
                    // (focus stays in the filter box), so Tab flips the sort order instead.
                    ToggleSort();
                    e.Handled = true;
                    break;
            }
        }

        /// <summary>Flips between the two sort orders. Checking a radio raises Sort_Changed, which refreshes the list.</summary>
        private void ToggleSort()
        {
            if (SortByLineRadio.IsChecked == true)
                SortByNameRadio.IsChecked = true;
            else
                SortByLineRadio.IsChecked = true;
        }

        private void MoveSelection(int delta)
        {
            int count = MemberListBox.Items.Count;
            if (count == 0)
                return;

            int index = MemberListBox.SelectedIndex + delta;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;

            MemberListBox.SelectedIndex = index;
            MemberListBox.ScrollIntoView(MemberListBox.SelectedItem);
        }

        private void ConfirmSelection()
        {
            if (MemberListBox.SelectedItem is MethodInfo member)
            {
                SelectedMember = member;
                _closing = true;
                DialogResult = true;
                Close();
            }
        }

        private void MemberListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            ConfirmSelection();
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // DragMove runs its own modal move loop and needs the mouse, so hand the
            // outside-click capture over for the duration of the drag.
            _outsideClick.Suspend();
            DragMove(); // borderless window: allow dragging by the header text
            _outsideClick.Resume();
        }

        private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => ApplyView();

        private void Window_Deactivated(object sender, System.EventArgs e)
        {
            CloseSafely(); // auto-close on focus loss to avoid a lingering window
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // Covers user-initiated close (X button, Alt+F4): Deactivated fires during
            // the closing sequence, so mark _closing first to avoid calling Close() again.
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
