using System;
using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class LayoutChecker
    {
        private readonly SourceText _source;
        private readonly List<Violation> _violations;

        public LayoutChecker(SourceText source, List<Violation> violations)
        {
            _source = source;
            _violations = violations;
        }

        public void Check(FileModel model)
        {
            CheckBlankRuns();

            foreach (NamespaceModel item in model.Namespaces)
            {
                CheckBrace(item.BraceOffset);
            }

            foreach (TypeModel type in model.Types)
            {
                CheckBrace(type.BodyStart);
                CheckMethods(type);
            }
        }

        private void CheckMethods(TypeModel type)
        {
            foreach (MethodModel method in type.Methods)
            {
                CheckBrace(method.BraceOffset);
            }
        }

        private void CheckBlankRuns()
        {
            int run = 0;

            for (int line = 0; line <= _source.Lines.Length; line++)
            {
                bool isBlank = line < _source.Lines.Length && _source.IsBlank(line) && _source.IsInsideLiteral(line) == false;

                if (isBlank)
                {
                    run++;
                    continue;
                }

                if (run > 1)
                    ReportBlankRun(line - run + 1, run - 1);

                run = 0;
            }
        }

        private void ReportBlankRun(int firstExtraLine, int extraCount)
        {
            string message = "more than one blank line in a row (" + extraCount + " extra)";
            Violation violation = new Violation(_source.Path, firstExtraLine + 1, "F001", Severity.Error, message);
            _violations.Add(violation.AttachFix(FixKind.RemoveLines, firstExtraLine, extraCount));
        }

        private void CheckBrace(int offset)
        {
            if (offset < 0)
                return;

            int line = _source.GetLineOf(offset);
            string clean = _source.Clean[line];
            bool isOwnLine = clean.TrimStart().StartsWith("{", StringComparison.Ordinal);
            bool isClosedOnLine = clean.IndexOf('}', offset - _source.LineStarts[line]) >= 0;

            if (isOwnLine || isClosedOnLine)
                return;

            _violations.Add(new Violation(_source.Path, line + 1, "F007", Severity.Warning, "opening brace goes on its own line"));
        }
    }
}
