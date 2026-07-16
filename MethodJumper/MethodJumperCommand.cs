using EnvDTE;
using EnvDTE80;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Windows.Interop;
using Task = System.Threading.Tasks.Task;

namespace MethodJumper
{
    /// <summary>
    /// Shortcut-triggered logic: read current document -> parse with Roslyn -> show popup -> move caret.
    /// </summary>
    internal sealed class MethodJumperCommand
    {
        public const int CommandId = 0x0100;         // Jump to Method
        public const int PropertyCommandId = 0x0101; // Jump to Property/Type

        /// <summary>Must match guidMethodJumperCmdSet in the .vsct file.</summary>
        public static readonly Guid CommandSet = new Guid("3f8a2b6e-9c41-4d27-a1b5-7e0d6c9f2a84");

        private static readonly HashSet<string> MethodKinds = new HashSet<string>
        {
            "Method", "Constructor", "Function"
        };

        private readonly AsyncPackage _package;

        private MethodJumperCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            _package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            commandService.AddCommand(new MenuCommand(
                (s, e) =>
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    Execute(methodsMode: true);
                },
                new CommandID(CommandSet, CommandId)));
            commandService.AddCommand(new MenuCommand(
                (s, e) =>
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    Execute(methodsMode: false);
                },
                new CommandID(CommandSet, PropertyCommandId)));
        }

        public static MethodJumperCommand Instance { get; private set; }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            // OleMenuCommandService must be obtained on the UI thread
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            var commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new MethodJumperCommand(package, commandService);
        }

        /// <param name="methodsMode">
        /// true: methods/constructors/functions. false: properties and type declarations.
        /// </param>
        private void Execute(bool methodsMode)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var dte = Package.GetGlobalService(typeof(SDTE)) as DTE2;
            var doc = dte?.ActiveDocument;
            if (doc == null)
                return;

            if (!(doc.Object("TextDocument") is TextDocument textDoc))
                return;

            string code = textDoc.StartPoint.CreateEditPoint().GetText(textDoc.EndPoint);

            string ext = Path.GetExtension(doc.FullName)?.ToLowerInvariant() ?? string.Empty;
            List<MethodInfo> members;
            switch (ext)
            {
                case ".cs":
                    members = ExtractMembers(code); // Roslyn
                    break;
                case ".c":
                case ".h":
                case ".cpp":
                case ".hpp":
                case ".cc":
                case ".hh":
                case ".cxx":
                case ".hxx":
                case ".inl":
                case ".java":
                    members = CStyleParser.ExtractMembers(code);
                    break;
                default:
                    dte.StatusBar.Text = "MethodJumper: Unsupported file type '" + ext + "' (supported: C#, C, C++, Java).";
                    return;
            }

            members = members
                .Where(m => MethodKinds.Contains(m.Kind) == methodsMode)
                .ToList();

            if (members.Count == 0)
            {
                dte.StatusBar.Text = methodsMode
                    ? "MethodJumper: No methods found in the current file."
                    : "MethodJumper: No properties or types found in the current file.";
                return;
            }

            // Sort alphabetically (case-insensitive); same name falls back to line order
            members = members
                .OrderBy(m => m.Name, System.StringComparer.OrdinalIgnoreCase)
                .ThenBy(m => m.Line)
                .ToList();

            var window = new MethodListWindow(members)
            {
                Title = methodsMode ? "Method Jumper — Methods" : "Method Jumper — Properties / Types"
            };
            // Set the VS main window as owner so the popup stays on the right screen and on top
            new WindowInteropHelper(window) { Owner = dte.MainWindow.HWnd };

            if (window.ShowDialog() == true && window.SelectedMember != null)
            {
                var selection = (TextSelection)doc.Selection;
                selection.MoveToLineAndOffset(window.SelectedMember.Line, 1);
                doc.Activate(); // return focus to the editor
            }
        }

        /// <summary>
        /// Currently parses Method / Constructor / Property. Extend here for Field, Enum, etc. as needed.
        /// </summary>
        private static List<MethodInfo> ExtractMembers(string code)
        {
            var result = new List<MethodInfo>();
            SyntaxNode root = CSharpSyntaxTree.ParseText(code).GetRoot();

            foreach (SyntaxNode node in root.DescendantNodes())
            {
                switch (node)
                {
                    case ConstructorDeclarationSyntax ctor:
                        result.Add(Create(ctor.Identifier.Text, "Constructor", node));
                        break;
                    case MethodDeclarationSyntax method:
                        result.Add(Create(method.Identifier.Text, "Method", node));
                        break;
                    case PropertyDeclarationSyntax prop:
                        result.Add(Create(prop.Identifier.Text, "Property", node));
                        break;
                }
            }

            return result.OrderBy(m => m.Line).ToList();
        }

        private static MethodInfo Create(string name, string kind, SyntaxNode node)
        {
            return new MethodInfo
            {
                Name = name,
                Kind = kind,
                Line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
                ContainingType = (node.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault())?.Identifier.Text ?? string.Empty
            };
        }
    }
}
