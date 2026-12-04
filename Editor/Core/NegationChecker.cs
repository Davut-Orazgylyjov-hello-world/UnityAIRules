using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class NegationChecker
    {
        private const string NegationRule = "F011";
        private const string NegationMessage = "negation with '!': write 'x == false' (a Unity object: 'obj == null', a type check: 'is not')";

        private static readonly Regex BangRegex = new Regex("!(?!=)", RegexOptions.Compiled);

        private static readonly HashSet<string> PrefixWords = new HashSet<string>
        {
            "return", "when", "case", "else", "do", "in", "yield", "and", "or", "not", "throw",
        };

        private readonly SourceText _source;
        private readonly List<Violation> _violations;
        private readonly string _text;

        public NegationChecker(SourceText source, List<Violation> violations)
        {
            _source = source;
            _violations = violations;
            _text = source.CleanText;
        }

        public void Check()
        {
            int reported = -1;

            foreach (Match match in BangRegex.Matches(_text))
            {
                int line = _source.GetLineOf(match.Index);

                if (line == reported || IsPrefix(match.Index) == false)
                    continue;

                reported = line;
                _violations.Add(new Violation(_source.Path, line + 1, NegationRule, Severity.Error, NegationMessage));
            }
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private bool IsPrefix(int index)
        {
            int previous = index - 1;

            while (previous >= 0 && char.IsWhiteSpace(_text[previous]))
            {
                previous--;
            }

            if (previous < 0)
                return true;

            char c = _text[previous];

            if (c == ')' || c == ']')
                return false;

            return IsWordChar(c) == false || PrefixWords.Contains(ReadWordEndingAt(previous));
        }

        private string ReadWordEndingAt(int end)
        {
            int start = end;

            while (start > 0 && IsWordChar(_text[start - 1]))
            {
                start--;
            }

            return _text.Substring(start, end - start + 1);
        }
    }
}
