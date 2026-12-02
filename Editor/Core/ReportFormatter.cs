using System.Collections.Generic;
using System.Text;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class ReportFormatter
    {
        public static string Format(List<Violation> violations, int checkedFiles, int maxLines, bool includeWarnings)
        {
            Guard.RequireNotNull(violations, nameof(violations));

            List<Violation> shown = includeWarnings ? violations : violations.FindAll(violation => violation.Severity == Severity.Error);
            int errors = violations.FindAll(violation => violation.Severity == Severity.Error).Count;
            int warnings = violations.Count - errors;

            if (shown.Count == 0)
                return "OK (" + checkedFiles + " files checked" + FormatHiddenWarnings(warnings, includeWarnings) + ")";

            StringBuilder builder = new StringBuilder();
            int printed = AppendViolations(builder, shown, maxLines);

            if (printed < shown.Count)
                builder.Append("... +").Append(shown.Count - printed).AppendLine(" more (add --max 0 to list all)");

            int fixable = violations.FindAll(violation => violation.Fix != FixKind.None).Count;
            builder.Append(errors).Append(" errors, ").Append(warnings).Append(" warnings in ").Append(CountFiles(shown)).Append(" of ").Append(checkedFiles).Append(" files.");

            if (fixable > 0)
                builder.Append(" Run 'fix' to auto-fix ").Append(fixable).Append('.');

            return builder.ToString();
        }

        private static string FormatHiddenWarnings(int warnings, bool includeWarnings)
        {
            return includeWarnings || warnings == 0 ? string.Empty : ", " + warnings + " warnings hidden";
        }

        private static int AppendViolations(StringBuilder builder, List<Violation> shown, int maxLines)
        {
            string currentPath = null;
            int printed = 0;

            foreach (Violation violation in shown)
            {
                if (maxLines > 0 && printed >= maxLines)
                    break;

                if (violation.Path != currentPath)
                {
                    currentPath = violation.Path;
                    builder.AppendLine(currentPath);
                }

                char severity = violation.Severity == Severity.Error ? 'E' : 'W';
                builder.Append("  ").Append(violation.Line).Append(' ').Append(severity).Append(' ').Append(violation.Rule).Append(' ').AppendLine(violation.Message);
                printed++;
            }

            return printed;
        }

        private static int CountFiles(List<Violation> violations)
        {
            HashSet<string> paths = new HashSet<string>();

            foreach (Violation violation in violations)
            {
                paths.Add(violation.Path);
            }

            return paths.Count;
        }
    }
}
