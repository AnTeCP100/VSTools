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
    ///    losing focus (Deactivated) also closes the window.
    /// </summary>
    public partial class MethodListWindow : Window
    {
        private readonly List<MethodInfo> _allMembers;
        private bool _closing;

        public MethodInfo SelectedMember { get; private set; }

        public MethodListWindow(List<MethodInfo> members)
        {
            InitializeComponent();
            _allMembers = members;
            MemberListBox.ItemsSource = _allMembers;

            Loaded += (s, e) =>
            {
                MemberListBox.SelectedIndex = 0;
                FilterBox.Focus(); // type to filter immediately; arrow keys still navigate the list
            };
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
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
            DragMove(); // borderless window: allow dragging by the header text
        }

        private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            string keyword = FilterBox.Text?.Trim() ?? string.Empty;

            // Simple substring match; can be replaced with fuzzy matching later
            MemberListBox.ItemsSource = keyword.Length == 0
                ? _allMembers
                : _allMembers.Where(m => m.Name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();

            MemberListBox.SelectedIndex = 0;
        }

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
