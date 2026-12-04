using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class CommentChecker
    {
        private const string CommentRule = "F008";
        private const string CommentMessage = "comments are forbidden: names must explain the code, extract the commented part into a method or variable whose name says it";

        private readonly SourceText _source;
        private readonly List<Violation> _violations;

        public CommentChecker(SourceText source, List<Violation> violations)
        {
            _source = source;
            _violations = violations;
        }

        public void Check()
        {
            int reported = -1;

            foreach (int line in _source.CommentStarts)
            {
                if (line == reported)
                    continue;

                reported = line;
                _violations.Add(new Violation(_source.Path, line + 1, CommentRule, Severity.Error, CommentMessage));
            }
        }
    }
}
