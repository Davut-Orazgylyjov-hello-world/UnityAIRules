using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class ZenjectUsageChecker
    {
        private const string OptionalRule = "Z001";
        private const string OptionalMessage = "optional injection is forbidden, it hides a missing binding: make the dependency required and add the binding to the installer";

        private static readonly Regex OptionalRegex = new Regex(
            @"\bInjectOptional(?:Attribute)?\b|\bInject\w*\s*\([^()]*\bOptional\s*=\s*true\b",
            RegexOptions.Compiled);

        private readonly SourceText _source;
        private readonly List<Violation> _violations;

        public ZenjectUsageChecker(SourceText source, List<Violation> violations)
        {
            _source = source;
            _violations = violations;
        }

        public void Check()
        {
            int reported = -1;

            foreach (Match match in OptionalRegex.Matches(_source.CleanText))
            {
                int line = _source.GetLineOf(match.Index);

                if (line == reported)
                    continue;

                reported = line;
                _violations.Add(new Violation(_source.Path, line + 1, OptionalRule, Severity.Error, OptionalMessage));
            }
        }
    }
}
