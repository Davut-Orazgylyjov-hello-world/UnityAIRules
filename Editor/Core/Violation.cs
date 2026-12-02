namespace DayZeroStudio.UnityAIRules.Core
{
    public enum Severity
    {
        Error,
        Warning,
    }

    public enum FixKind
    {
        None,
        RemoveLines,
        InsertBlankLine,
        SplitLine,
    }

    public sealed class Violation
    {
        public Violation(string path, int line, string rule, Severity severity, string message)
        {
            Guard.RequireNotNull(path, nameof(path));
            Guard.RequireNotNull(rule, nameof(rule));
            Guard.RequireNotNull(message, nameof(message));

            Path = path;
            Line = line;
            Rule = rule;
            Severity = severity;
            Message = message;
        }

        public string Path { get; }

        public int Line { get; }

        public string Rule { get; }

        public Severity Severity { get; }

        public string Message { get; }

        public FixKind Fix { get; private set; }

        public int FixLine { get; private set; }

        public int FixCount { get; private set; }

        public int FixColumn { get; private set; }

        public string FixIndent { get; private set; } = string.Empty;

        public Violation AttachFix(FixKind kind, int lineIndex, int count)
        {
            Fix = kind;
            FixLine = lineIndex;
            FixCount = count;
            return this;
        }

        public Violation AttachSplit(int lineIndex, int column, string indent)
        {
            Guard.RequireNotNull(indent, nameof(indent));

            Fix = FixKind.SplitLine;
            FixLine = lineIndex;
            FixColumn = column;
            FixIndent = indent;
            return this;
        }
    }
}
