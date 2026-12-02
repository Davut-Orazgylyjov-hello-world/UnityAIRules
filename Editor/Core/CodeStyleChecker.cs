using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class CodeStyleChecker
    {
        private const int MaxFixPasses = 8;
        private const char ByteOrderMark = '\uFEFF';
        private const string EncodingRule = "F000";
        private const string EncodingMessage = "file is not valid UTF-8: auto-fix is skipped, re-save it as UTF-8";

        private static readonly UTF8Encoding StrictEncoding = new UTF8Encoding(false, true);

        public static List<Violation> CheckText(string path, string text, RulesConfig config)
        {
            Guard.RequireNotNull(path, nameof(path));
            Guard.RequireNotNull(text, nameof(text));
            Guard.RequireNotNull(config, nameof(config));

            List<Violation> violations = new List<Violation>();
            SourceText source = SourceText.Parse(path, text);
            FileModel model = new DeclarationScanner(source).Scan();
            new NamingChecker(path, config, violations).Check(model);
            new LayoutChecker(source, violations).Check(model);
            new ControlFlowChecker(source, config, violations).Check();
            new UnityUsageChecker(source, violations).Check(model);
            new ZenjectUsageChecker(source, violations).Check();
            violations.Sort(CompareByLine);
            return violations;
        }

        public static List<Violation> CheckFile(string projectRoot, string relativePath, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(relativePath, nameof(relativePath));
            Guard.RequireNotNull(config, nameof(config));

            string absolutePath = Path.Combine(projectRoot, relativePath);
            bool isValid = TryDecode(File.ReadAllBytes(absolutePath), out string text);

            if (isValid)
                return CheckText(relativePath, text, config);

            List<Violation> violations = CheckText(relativePath, File.ReadAllText(absolutePath), config);
            violations.Insert(0, new Violation(relativePath, 1, EncodingRule, Severity.Warning, EncodingMessage));
            return violations;
        }

        public static FileModel ReadModel(string path, string text)
        {
            Guard.RequireNotNull(path, nameof(path));
            Guard.RequireNotNull(text, nameof(text));

            return new DeclarationScanner(SourceText.Parse(path, text)).Scan();
        }

        public static string FixText(string path, string text, RulesConfig config, out int fixedCount)
        {
            Guard.RequireNotNull(path, nameof(path));
            Guard.RequireNotNull(text, nameof(text));
            Guard.RequireNotNull(config, nameof(config));

            string current = text;
            fixedCount = 0;

            for (int pass = 0; pass < MaxFixPasses; pass++)
            {
                List<Violation> fixable = CheckText(path, current, config).FindAll(violation => violation.Fix != FixKind.None);

                if (fixable.Count == 0)
                    break;

                current = Apply(current, fixable);
                fixedCount += fixable.Count;
            }

            return current;
        }

        public static int FixFile(string projectRoot, string relativePath, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(relativePath, nameof(relativePath));
            Guard.RequireNotNull(config, nameof(config));

            string absolutePath = Path.Combine(projectRoot, relativePath);

            if (TryDecode(File.ReadAllBytes(absolutePath), out string text) == false)
                return 0;

            string result = FixText(relativePath, text, config, out int fixedCount);

            if (fixedCount > 0)
                File.WriteAllBytes(absolutePath, StrictEncoding.GetBytes(result));

            return fixedCount;
        }

        private static bool TryDecode(byte[] bytes, out string text)
        {
            try
            {
                text = StrictEncoding.GetString(bytes);
                return true;
            }
            catch (DecoderFallbackException)
            {
                text = string.Empty;
                return false;
            }
        }

        private static int CompareByLine(Violation left, Violation right)
        {
            int byLine = left.Line.CompareTo(right.Line);
            return byLine != 0 ? byLine : string.CompareOrdinal(left.Rule, right.Rule);
        }

        private static int CompareByFixOrder(Violation left, Violation right)
        {
            int byLine = right.FixLine.CompareTo(left.FixLine);
            bool isLeftSplit = left.Fix == FixKind.SplitLine;
            bool isRightSplit = right.Fix == FixKind.SplitLine;
            return byLine != 0 ? byLine : isRightSplit.CompareTo(isLeftSplit);
        }

        private static string Apply(string text, List<Violation> fixable)
        {
            bool hasBom = text.Length > 0 && text[0] == ByteOrderMark;
            string body = hasBom ? text.Substring(1) : text;
            bool hasLoneReturns = body.Replace("\r\n", string.Empty).IndexOf('\r') >= 0;

            if (hasLoneReturns)
                body = body.Replace("\r\n", "\n").Replace('\r', '\n');

            List<string> lines = new List<string>(body.Split('\n'));
            fixable.Sort(CompareByFixOrder);

            foreach (Violation violation in fixable)
            {
                ApplyFix(lines, violation);
            }

            string joined = string.Join("\n", lines);
            return hasBom ? ByteOrderMark + joined : joined;
        }

        private static void ApplyFix(List<string> lines, Violation violation)
        {
            int index = violation.FixLine;

            if (index < 0 || index > lines.Count)
                return;

            if (violation.Fix == FixKind.InsertBlankLine)
            {
                lines.Insert(index, BuildBlankLine(lines, index));
                return;
            }

            if (violation.Fix == FixKind.SplitLine)
            {
                SplitLine(lines, violation);
                return;
            }

            int count = Math.Min(violation.FixCount, lines.Count - index);
            lines.RemoveRange(index, count);
        }

        private static void SplitLine(List<string> lines, Violation violation)
        {
            int index = violation.FixLine;
            int column = violation.FixColumn;

            if (index >= lines.Count || column <= 0 || column >= lines[index].Length)
                return;

            string line = lines[index];
            string ending = line.EndsWith("\r", StringComparison.Ordinal) ? "\r" : string.Empty;
            lines[index] = line.Substring(0, column).TrimEnd() + ending;
            lines.Insert(index + 1, violation.FixIndent + line.Substring(column));
        }

        private static string BuildBlankLine(List<string> lines, int index)
        {
            string neighbor = index > 0 ? lines[index - 1] : lines[0];
            return neighbor.EndsWith("\r", StringComparison.Ordinal) ? "\r" : string.Empty;
        }
    }
}
