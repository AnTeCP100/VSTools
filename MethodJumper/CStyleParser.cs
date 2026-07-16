using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MethodJumper
{
    /// <summary>
    /// Heuristic parser for C-style languages (C, C++, Java).
    /// Instead of building a full syntax tree, it scans brace-delimited headers:
    /// any statement that ends with '(...)' right before a '{' is a candidate
    /// function/method definition. Type declarations (class/struct/...) are also
    /// captured and tracked as containing-type context.
    /// Known limitations: C++ operator overloads, K&amp;R style C, and exotic macros
    /// are not detected.
    /// </summary>
    internal static class CStyleParser
    {
        private static readonly HashSet<string> ControlKeywords = new HashSet<string>
        {
            "if", "for", "while", "switch", "catch", "return", "sizeof", "new",
            "delete", "throw", "else", "do", "using", "assert", "synchronized",
            "case", "typedef", "lock", "foreach"
        };

        private static readonly Regex TypeDeclRegex = new Regex(
            @"\b(?<kind>enum\s+(?:class|struct)|class|struct|interface|enum|union)\s+(?<name>\w+)",
            RegexOptions.Compiled);

        private static readonly Regex AnnotationRegex = new Regex(
            @"@\w+(\s*\([^)]*\))?", RegexOptions.Compiled);

        private static readonly Regex TemplateRegex = new Regex(
            @"template\s*<[^<>]*>", RegexOptions.Compiled);

        private static readonly Regex CtorInitListRegex = new Regex(
            @"\)\s*:(?!:)", RegexOptions.Compiled);

        private static readonly Regex TrailingQualifiersRegex = new Regex(
            @"(\s*(const|override|final|noexcept(\([^)]*\))?|throws\s+[\w.,\s]+|->\s*[\w:<>&\*\s]*))+\s*$",
            RegexOptions.Compiled);

        private static readonly Regex NameRegex = new Regex(
            @"(?<name>~?\w+(\s*::\s*~?\w+)*)\s*$", RegexOptions.Compiled);

        private sealed class TypeScope
        {
            public string Name;
            public int Depth;
        }

        public static List<MethodInfo> ExtractMembers(string code)
        {
            var result = new List<MethodInfo>();
            string clean = StripCommentsAndLiterals(code);

            var typeStack = new Stack<TypeScope>();
            var buffer = new StringBuilder();
            int braceDepth = 0;
            int line = 1;
            int headerStartLine = -1;

            foreach (char c in clean)
            {
                if (c == '\n')
                    line++;

                if (c == '{')
                {
                    string header = buffer.ToString();
                    if (!TryAddTypeDecl(header, headerStartLine, braceDepth, typeStack, result))
                        TryAddFunction(header, headerStartLine, typeStack, result);
                    braceDepth++;
                    buffer.Clear();
                    headerStartLine = -1;
                }
                else if (c == '}')
                {
                    braceDepth--;
                    while (typeStack.Count > 0 && typeStack.Peek().Depth >= braceDepth)
                        typeStack.Pop();
                    buffer.Clear();
                    headerStartLine = -1;
                }
                else if (c == ';')
                {
                    buffer.Clear();
                    headerStartLine = -1;
                }
                else
                {
                    if (headerStartLine < 0)
                    {
                        if (char.IsWhiteSpace(c))
                            continue; // skip leading whitespace so buffer starts at headerStartLine
                        headerStartLine = line;
                    }
                    buffer.Append(c);
                }
            }

            return result.OrderBy(m => m.Line).ToList();
        }

        private static bool TryAddTypeDecl(string header, int headerStartLine, int braceDepth,
            Stack<TypeScope> typeStack, List<MethodInfo> result)
        {
            // Space-pad templates so "template<class T>" is not mistaken for a class decl
            string padded = ReplaceWithSpaces(TemplateRegex, header);
            Match m = TypeDeclRegex.Match(padded);
            if (!m.Success)
                return false;

            string kindWord = m.Groups["kind"].Value.Split(' ', '\t')[0];
            string kind = char.ToUpperInvariant(kindWord[0]) + kindWord.Substring(1);
            string name = m.Groups["name"].Value;

            result.Add(new MethodInfo
            {
                Name = name,
                Kind = kind,
                Line = headerStartLine + CountNewlines(header, m.Index),
                ContainingType = typeStack.Count > 0 ? typeStack.Peek().Name : string.Empty
            });

            typeStack.Push(new TypeScope { Name = name, Depth = braceDepth });
            return true;
        }

        private static void TryAddFunction(string header, int headerStartLine,
            Stack<TypeScope> typeStack, List<MethodInfo> result)
        {
            if (string.IsNullOrWhiteSpace(header))
                return;

            // Index-preserving cleanups so line numbers can be computed from the original text
            header = ReplaceWithSpaces(AnnotationRegex, header);   // Java annotations
            header = ReplaceWithSpaces(TemplateRegex, header);     // C++ template prefixes

            // Cut a C++ constructor initializer list: "Foo(int x) : m_x(x)" -> "Foo(int x)"
            Match init = CtorInitListRegex.Match(header);
            if (init.Success)
                header = header.Substring(0, init.Index + 1);

            // Strip trailing qualifiers: const / override / noexcept / throws / trailing return
            Match trail = TrailingQualifiersRegex.Match(header);
            if (trail.Success)
                header = header.Substring(0, trail.Index);

            header = header.TrimEnd();
            if (header.Length == 0 || header[header.Length - 1] != ')')
                return;

            // Find the '(' matching the final ')'
            int depth = 0, open = -1;
            for (int i = header.Length - 1; i >= 0; i--)
            {
                if (header[i] == ')') depth++;
                else if (header[i] == '(' && --depth == 0) { open = i; break; }
            }
            if (open <= 0)
                return;

            string before = header.Substring(0, open);

            // Reject assignments / lambdas: '=' at top level means this is not a definition
            int d = 0;
            foreach (char ch in before)
            {
                if (ch == '(' || ch == '[') d++;
                else if (ch == ')' || ch == ']') d--;
                else if (ch == '=' && d == 0) return;
            }

            Match nameMatch = NameRegex.Match(before);
            if (!nameMatch.Success)
                return;

            string name = Regex.Replace(nameMatch.Groups["name"].Value, @"\s+", "");
            string lastPart = name.Contains("::")
                ? name.Substring(name.LastIndexOf("::", System.StringComparison.Ordinal) + 2)
                : name;
            if (ControlKeywords.Contains(name) || ControlKeywords.Contains(lastPart.TrimStart('~')))
                return;

            // Reject chained calls like "list.forEach(item)" — name preceded by '.'
            int nameStart = nameMatch.Groups["name"].Index;
            if (nameStart > 0 && before[nameStart - 1] == '.')
                return;

            result.Add(new MethodInfo
            {
                Name = name,
                Kind = typeStack.Count > 0 ? "Method" : "Function",
                Line = headerStartLine + CountNewlines(header, nameStart),
                ContainingType = typeStack.Count > 0 ? typeStack.Peek().Name : string.Empty
            });
        }

        private static string ReplaceWithSpaces(Regex regex, string input)
        {
            return regex.Replace(input, m => new string(' ', m.Length));
        }

        private static int CountNewlines(string text, int endIndex)
        {
            int count = 0;
            for (int i = 0; i < endIndex && i < text.Length; i++)
                if (text[i] == '\n') count++;
            return count;
        }

        /// <summary>
        /// Replaces comments, string/char literals, and preprocessor lines with spaces,
        /// preserving newlines so line numbers stay accurate.
        /// </summary>
        private static string StripCommentsAndLiterals(string code)
        {
            var sb = new StringBuilder(code.Length);
            int i = 0;
            bool atLineStart = true;

            while (i < code.Length)
            {
                char c = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    while (i < code.Length && code[i] != '\n') { sb.Append(' '); i++; }
                }
                else if (c == '/' && next == '*')
                {
                    sb.Append("  "); i += 2;
                    while (i < code.Length && !(code[i] == '*' && i + 1 < code.Length && code[i + 1] == '/'))
                    {
                        sb.Append(code[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    if (i < code.Length) { sb.Append("  "); i += 2; }
                }
                else if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(' '); i++;
                    while (i < code.Length && code[i] != quote && code[i] != '\n')
                    {
                        if (code[i] == '\\' && i + 1 < code.Length) { sb.Append("  "); i += 2; continue; }
                        sb.Append(' '); i++;
                    }
                    if (i < code.Length && code[i] == quote) { sb.Append(' '); i++; }
                }
                else if (c == '#' && atLineStart)
                {
                    // Preprocessor directive (C/C++): blank out the whole line, honoring '\' continuations
                    while (i < code.Length)
                    {
                        if (code[i] == '\n')
                        {
                            bool continued = i > 0 && code[i - 1] == '\r'
                                ? i >= 2 && code[i - 2] == '\\'
                                : i >= 1 && code[i - 1] == '\\';
                            sb.Append('\n'); i++;
                            if (!continued) break;
                        }
                        else { sb.Append(' '); i++; }
                    }
                }
                else
                {
                    sb.Append(c); i++;
                }

                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    atLineStart = last == '\n' || (atLineStart && char.IsWhiteSpace(last));
                }
            }

            return sb.ToString();
        }
    }
}
