using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using Task = System.Threading.Tasks.Task;

namespace MethodJumper
{
    /// <summary>
    /// Shortcut-triggered logic: read the VS Error List -> (optionally) filter to the
    /// current file -> show popup -> open the target file and move the caret to the line.
    /// </summary>
    internal sealed class ErrorListCommand
    {
        public const int CommandId = 0x0102; // Show Error List

        /// <summary>Must match guidMethodJumperCmdSet in the .vsct file.</summary>
        public static readonly Guid CommandSet = new Guid("3f8a2b6e-9c41-4d27-a1b5-7e0d6c9f2a84");

        private readonly AsyncPackage _package;

        private ErrorListCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            _package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            commandService.AddCommand(new MenuCommand(
                (s, e) =>
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    Execute();
                },
                new CommandID(CommandSet, CommandId)));
        }

        public static ErrorListCommand Instance { get; private set; }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            var commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new ErrorListCommand(package, commandService);
        }

        /// <summary>Public entry point used by <see cref="JumperPopups"/> when swapping popups.</summary>
        public void ShowErrors()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Execute();
        }

        private void Execute()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var dte = Package.GetGlobalService(typeof(SDTE)) as DTE2;
            if (dte == null)
                return;

            JumperPopups.RefreshBindings(dte); // read current shortcuts so switching honors rebinds

            try
            {
                string currentFile = string.Empty;
                try { currentFile = dte.ActiveDocument?.FullName ?? string.Empty; }
                catch { /* ActiveDocument can throw in some editor states; ignore. */ }

                // Always show the popup, even with no errors (it displays "No matching items").
                List<ErrorInfo> errors = ReadErrors(dte);

                var window = new ErrorListWindow(errors, currentFile);
                new System.Windows.Interop.WindowInteropHelper(window) { Owner = dte.MainWindow.HWnd };

                // Modal: guarantees the popup gets keyboard focus (Esc / arrows / typing).
                if (window.ShowDialog() == true && window.SelectedError != null)
                {
                    Navigate(dte, window.SelectedError);
                }
                else if (window.SwitchRequest != JumperTarget.None)
                {
                    // User pressed another MethodJumper shortcut: open that popup now.
                    JumperPopups.Open(window.SwitchRequest);
                }
            }
            catch (Exception ex)
            {
                dte.StatusBar.Text = "ErrorList: " + ex.Message;
            }
        }

        /// <summary>Reads the current contents of the Error List tool window.</summary>
        private static List<ErrorInfo> ReadErrors(DTE2 dte)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var result = new List<ErrorInfo>();

            ErrorList errorList = dte.ToolWindows.ErrorList;
            ErrorItems items = errorList.ErrorItems;
            int count = items.Count; // ErrorItems is 1-based

            for (int i = 1; i <= count; i++)
            {
                // Read each item defensively: a single malformed COM item must not
                // take down Visual Studio.
                try
                {
                    ErrorItem item = items.Item(i);
                    var info = new ErrorInfo();

                    try { info.Level = MapLevel(item.ErrorLevel); } catch { info.Level = "Message"; }
                    try { info.Description = item.Description; } catch { info.Description = string.Empty; }
                    try { info.Line = item.Line; } catch { info.Line = 0; }
                    try { info.Column = item.Column; } catch { info.Column = 0; }
                    try { info.FileName = item.FileName; } catch { info.FileName = string.Empty; }
                    try { info.Project = item.Project; } catch { info.Project = string.Empty; }

                    result.Add(info);
                }
                catch
                {
                    // Skip items we cannot read at all.
                }
            }

            return result;
        }

        private static string MapLevel(vsBuildErrorLevel level)
        {
            switch (level)
            {
                case vsBuildErrorLevel.vsBuildErrorLevelHigh: return "Error";
                case vsBuildErrorLevel.vsBuildErrorLevelMedium: return "Warning";
                default: return "Message";
            }
        }

        /// <summary>Opens the target file (if needed) and moves the caret to the error line.</summary>
        private static void Navigate(DTE2 dte, ErrorInfo error)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            if (!error.HasLocation)
            {
                dte.StatusBar.Text = "ErrorList: This item has no source location to jump to.";
                return;
            }

            try
            {
                Window win = dte.ItemOperations.OpenFile(error.FileName);
                win?.Activate();

                Document doc = dte.ActiveDocument;
                if (doc?.Selection is TextSelection selection)
                {
                    int column = error.Column > 0 ? error.Column : 1;
                    selection.MoveToLineAndOffset(error.Line, column);
                    doc.Activate();
                }
            }
            catch (Exception ex)
            {
                dte.StatusBar.Text = "ErrorList: Could not open the file — " + ex.Message;
            }
        }
    }
}
