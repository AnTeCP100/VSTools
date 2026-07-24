using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace MethodJumper
{
    /// <summary>Which MethodJumper popup a running popup wants to switch to.</summary>
    internal enum JumperTarget
    {
        None,
        Methods,
        Properties,
        Errors
    }

    /// <summary>
    /// Lets an open (modal) MethodJumper popup swap itself for another one: the popup detects the
    /// user's actual shortcut for another MethodJumper command, closes, and the command layer opens
    /// the requested popup. Shortcuts are read live from VS, so rebinding them keeps switching working.
    /// </summary>
    internal static class JumperPopups
    {
        private struct SwitchBinding
        {
            public bool Ctrl, Alt, Shift;
            public Key Key;
            public JumperTarget Target;
        }

        // Command IDs — must match MethodJumperPackage.vsct.
        private const string CmdSetGuid = "{3f8a2b6e-9c41-4d27-a1b5-7e0d6c9f2a84}";
        private const int MethodCmdId = 0x0100;
        private const int PropertyCmdId = 0x0101;
        private const int ErrorCmdId = 0x0102;

        private static List<SwitchBinding> _bindings = new List<SwitchBinding>();

        // GetAsyncKeyState reads the physical key state directly (not the thread message queue),
        // so it sees Alt even though VS strips the Alt key message before it reaches this thread.
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12; // Alt

        private static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        /// <summary>Reads the three commands' current key bindings from VS. Call before showing a popup.</summary>
        public static void RefreshBindings(DTE2 dte)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var list = new List<SwitchBinding>();
            AddCommandBindings(dte, MethodCmdId, JumperTarget.Methods, list);
            AddCommandBindings(dte, PropertyCmdId, JumperTarget.Properties, list);
            AddCommandBindings(dte, ErrorCmdId, JumperTarget.Errors, list);

            // Fallback to the defaults if VS reported no bindings (e.g. reading failed).
            if (list.Count == 0)
            {
                list.Add(new SwitchBinding { Ctrl = true, Alt = true, Shift = false, Key = Key.T, Target = JumperTarget.Methods });
                list.Add(new SwitchBinding { Ctrl = true, Alt = true, Shift = true, Key = Key.T, Target = JumperTarget.Properties });
                list.Add(new SwitchBinding { Ctrl = true, Alt = true, Shift = false, Key = Key.E, Target = JumperTarget.Errors });
            }

            _bindings = list;
        }

        private static void AddCommandBindings(DTE2 dte, int id, JumperTarget target, List<SwitchBinding> list)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                EnvDTE.Command cmd = dte.Commands.Item(CmdSetGuid, id);
                if (!(cmd?.Bindings is object[] bindings))
                    return;

                foreach (object o in bindings)
                {
                    SwitchBinding? parsed = ParseChord(o as string);
                    if (parsed.HasValue)
                    {
                        var b = parsed.Value;
                        b.Target = target;
                        list.Add(b);
                    }
                }
            }
            catch
            {
                // If a command's bindings can't be read, fall back to defaults (handled by caller).
            }
        }

        /// <summary>Parses a DTE binding string like "Global::Ctrl+Alt+E" or "文字編輯器::Ctrl+E".</summary>
        private static SwitchBinding? ParseChord(string binding)
        {
            if (string.IsNullOrWhiteSpace(binding))
                return null;

            int idx = binding.IndexOf("::", StringComparison.Ordinal);
            string chord = idx >= 0 ? binding.Substring(idx + 2) : binding;

            string[] parts = chord.Split('+');
            if (parts.Length == 0)
                return null;

            bool ctrl = false, alt = false, shift = false;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string p = parts[i].Trim().ToLowerInvariant();
                if (p == "ctrl") ctrl = true;
                else if (p == "alt") alt = true;
                else if (p == "shift") shift = true;
            }

            string keyToken = parts[parts.Length - 1].Trim();
            if (!Enum.TryParse(keyToken, true, out Key key))
                return null;

            return new SwitchBinding { Ctrl = ctrl, Alt = alt, Shift = shift, Key = key };
        }

        /// <summary>Opens the popup for the requested target. Called after a popup requests a switch.</summary>
        public static void Open(JumperTarget target)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            switch (target)
            {
                case JumperTarget.Methods:
                    MethodJumperCommand.Instance?.ShowMethods();
                    break;
                case JumperTarget.Properties:
                    MethodJumperCommand.Instance?.ShowProperties();
                    break;
                case JumperTarget.Errors:
                    ErrorListCommand.Instance?.ShowErrors();
                    break;
            }
        }

        /// <summary>
        /// Detects whether a key gesture inside a popup matches one of the MethodJumper commands'
        /// current bindings, so the popup can swap itself for the requested one.
        /// </summary>
        public static JumperTarget DetectSwitch(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            bool ctrl = Down(VK_CONTROL);
            bool alt = Down(VK_MENU);
            bool shift = Down(VK_SHIFT);

            JumperTarget result = JumperTarget.None;
            foreach (SwitchBinding b in _bindings)
            {
                if (b.Key == key && b.Ctrl == ctrl && b.Alt == alt && b.Shift == shift)
                {
                    result = b.Target;
                    break;
                }
            }

            return result;
        }
    }
}
