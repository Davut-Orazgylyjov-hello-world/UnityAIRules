using System;
using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class ControlFlowChecker
    {
        private sealed class Statement
        {
            public Statement(string keyword, int startLine)
            {
                Keyword = keyword;
                StartLine = startLine;
                Branches = new List<bool>();
                Blocks = new List<KeyValuePair<int, int>>();
            }

            public string Keyword { get; }

            public int StartLine { get; }

            public List<bool> Branches { get; }

            public List<KeyValuePair<int, int>> Blocks { get; }
        }

        private const string IndentUnit = "    ";

        private static readonly HashSet<string> HeaderKeywords = new HashSet<string>
        {
            "for", "foreach", "while", "switch", "lock", "using", "fixed",
        };

        private readonly SourceText _source;
        private readonly RulesConfig _config;
        private readonly List<Violation> _violations;
        private readonly string _text;
        private readonly HashSet<int> _embeddedLines = new HashSet<int>();
        private readonly HashSet<int> _tailOffsets = new HashSet<int>();
        private readonly HashSet<int> _reportedGaps = new HashSet<int>();
        private readonly HashSet<int> _splitLines = new HashSet<int>();
        private readonly List<KeyValuePair<int, int>> _ifBlocks = new List<KeyValuePair<int, int>>();

        public ControlFlowChecker(SourceText source, RulesConfig config, List<Violation> violations)
        {
            _source = source;
            _config = config;
            _violations = violations;
            _text = source.CleanText;
        }

        public void Check()
        {
            for (int line = 0; line < _source.Clean.Length; line++)
            {
                CheckLine(line);
            }
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private void CheckLine(int line)
        {
            if (_source.IsInsideLiteral(line))
                return;

            string clean = _source.Clean[line];
            int column = HeaderParser.SkipWhitespace(clean, 0);

            if (column >= clean.Length)
                return;

            int offset = _source.LineStarts[line] + column;

            if (_tailOffsets.Contains(offset))
                return;

            int keywordOffset = SkipAwait(offset);
            string keyword = ReadWord(keywordOffset);

            if (IsControlStart(keyword, keywordOffset) == false)
                return;

            Statement statement = new Statement(keyword, line);
            int end = ParseControl(keyword, keywordOffset + keyword.Length, statement);

            if (end < 0)
                return;

            int endLine = _source.GetLineOf(end);
            CheckBraces(statement);
            CheckBranches(statement);
            CheckNesting(statement, keywordOffset);

            if (_embeddedLines.Contains(line))
                return;

            CheckBlankBefore(statement);
            CheckBlankAfter(statement, endLine);
        }

        private bool IsControlStart(string keyword, int offset)
        {
            int next = SkipWhitespace(offset + keyword.Length);
            char following = next < _text.Length ? _text[next] : '\0';

            if (keyword == "if" || HeaderKeywords.Contains(keyword))
                return following == '(';

            if (keyword == "try")
                return following == '{';

            return keyword == "do";
        }

        private int SkipAwait(int offset)
        {
            return ReadWord(offset) == "await" ? SkipWhitespace(offset + 5) : offset;
        }

        private int SkipWhitespace(int offset)
        {
            return HeaderParser.SkipWhitespace(_text, offset);
        }

        private string ReadWord(int offset)
        {
            int end = offset;

            while (end < _text.Length && IsWordChar(_text[end]))
            {
                end++;
            }

            return _text.Substring(offset, end - offset);
        }

        private bool IsWordAt(int offset, string word)
        {
            return offset < _text.Length && ReadWord(offset) == word;
        }

        private int MatchPair(int open, char opening, char closing)
        {
            int depth = 0;

            for (int i = open; i < _text.Length; i++)
            {
                char c = _text[i];

                if (c == opening)
                    depth++;

                if (c == closing)
                    depth--;

                if (depth == 0)
                    return i;
            }

            return -1;
        }

        private int SkipCondition(int offset)
        {
            int open = SkipWhitespace(offset);

            if (open >= _text.Length || _text[open] != '(')
                return -1;

            int close = MatchPair(open, '(', ')');
            return close < 0 ? -1 : close + 1;
        }

        private int ParseStatement(int offset)
        {
            int start = SkipWhitespace(offset);

            if (start >= _text.Length)
                return -1;

            int keywordOffset = SkipAwait(start);
            string keyword = ReadWord(keywordOffset);

            if (IsControlStart(keyword, keywordOffset) == false)
                return ParseSimple(start);

            int line = _source.GetLineOf(start);
            bool isLineStart = HeaderParser.SkipWhitespace(_source.Clean[line], 0) == start - _source.LineStarts[line];

            if (isLineStart)
                _embeddedLines.Add(line);

            return ParseControl(keyword, keywordOffset + keyword.Length, new Statement(keyword, line));
        }

        private int ParseControl(string keyword, int offset, Statement statement)
        {
            switch (keyword)
            {
                case "if":
                    return ParseIf(offset, statement);
                case "do":
                    return ParseDo(offset, statement);
                case "try":
                    return ParseTry(offset, statement);
                default:
                    return ParseHeaderAndBody(offset, statement);
            }
        }

        private int ParseSimple(int offset)
        {
            if (_text[offset] == '{')
                return MatchPair(offset, '{', '}');

            int round = 0;
            int curly = 0;

            for (int i = offset; i < _text.Length; i++)
            {
                char c = _text[i];

                if (c == '(')
                    round++;

                if (c == ')')
                    round--;

                if (c == '{')
                    curly++;

                if (c == '}')
                    curly--;

                if (curly < 0)
                    return -1;

                if (c == ';' && round <= 0 && curly == 0)
                    return i;
            }

            return -1;
        }

        private int ParseEmbedded(int owner, int offset, Statement statement, out bool isBlock)
        {
            int start = SkipWhitespace(offset);
            isBlock = start < _text.Length && _text[start] == '{';

            if (start >= _text.Length)
                return -1;

            if (isBlock == false)
            {
                CheckOwnLine(owner, offset, start);
                return ParseStatement(start);
            }

            int close = MatchPair(start, '{', '}');

            if (close >= 0)
                statement.Blocks.Add(new KeyValuePair<int, int>(start, close));

            return close;
        }

        private int ParseHeaderAndBody(int offset, Statement statement)
        {
            int body = SkipCondition(offset);
            return body < 0 ? -1 : ParseEmbedded(offset, body, statement, out bool _);
        }

        private int ParseIf(int offset, Statement statement)
        {
            int body = SkipCondition(offset);

            if (body < 0)
                return -1;

            int end = ParseEmbedded(offset, body, statement, out bool isBlock);

            if (end < 0)
                return -1;

            statement.Branches.Add(isBlock);
            int next = SkipWhitespace(end + 1);

            if (IsWordAt(next, "else") == false)
                return end;

            if (isBlock == false)
                CheckElseLine(offset, end, next);

            int afterElse = SkipWhitespace(next + 4);

            if (IsWordAt(afterElse, "if"))
            {
                _embeddedLines.Add(_source.GetLineOf(afterElse));
                return ParseIf(afterElse + 2, statement);
            }

            int elseEnd = ParseEmbedded(next, next + 4, statement, out bool isElseBlock);

            if (elseEnd >= 0)
                statement.Branches.Add(isElseBlock);

            return elseEnd;
        }

        private int ParseDo(int offset, Statement statement)
        {
            int end = ParseEmbedded(offset, offset, statement, out bool _);

            if (end < 0)
                return -1;

            int tail = SkipWhitespace(end + 1);

            if (IsWordAt(tail, "while") == false)
                return end;

            _tailOffsets.Add(tail);
            int afterCondition = SkipCondition(tail + 5);

            if (afterCondition < 0)
                return end;

            int semicolon = SkipWhitespace(afterCondition);
            return semicolon < _text.Length && _text[semicolon] == ';' ? semicolon : afterCondition - 1;
        }

        private int ParseTry(int offset, Statement statement)
        {
            int end = ParseEmbedded(offset, offset, statement, out bool _);

            while (end >= 0)
            {
                int next = SkipWhitespace(end + 1);
                int body = FindHandlerBody(next);

                if (body < 0)
                    break;

                end = ParseEmbedded(body, body, statement, out bool _);
            }

            return end;
        }

        private int FindHandlerBody(int offset)
        {
            if (IsWordAt(offset, "finally"))
                return offset + 7;

            if (IsWordAt(offset, "catch") == false)
                return -1;

            int position = SkipWhitespace(offset + 5);

            if (position < _text.Length && _text[position] == '(')
                position = SkipCondition(position);

            if (position < 0)
                return -1;

            int filter = SkipWhitespace(position);
            return IsWordAt(filter, "when") ? SkipCondition(filter + 4) : position;
        }

        private void CheckBraces(Statement statement)
        {
            foreach (KeyValuePair<int, int> block in statement.Blocks)
            {
                int line = _source.GetLineOf(block.Key);
                bool isSingleLine = line == _source.GetLineOf(block.Value);
                bool isOwnLine = _source.Clean[line].TrimStart().StartsWith("{", StringComparison.Ordinal);

                if (isOwnLine)
                    continue;

                if (isSingleLine)
                    Add(line, "F006", Severity.Error, "statement body goes on its own line");
                else
                    Add(line, "F007", Severity.Warning, "opening brace goes on its own line");
            }
        }

        private void CheckOwnLine(int owner, int headerEnd, int bodyStart)
        {
            int line = _source.GetLineOf(bodyStart);
            bool isSameLine = headerEnd > 0 && _source.GetLineOf(headerEnd - 1) == line;

            if (isSameLine == false || _splitLines.Contains(line))
                return;

            _splitLines.Add(line);
            string indent = GetIndent(_source.GetLineOf(owner));
            string unit = indent.IndexOf('\t') >= 0 ? "\t" : IndentUnit;
            Violation violation = Add(line, "F006", Severity.Error, "statement body goes on its own line");
            violation.AttachSplit(line, bodyStart - _source.LineStarts[line], indent + unit);
        }

        private void CheckElseLine(int owner, int branchEnd, int elseOffset)
        {
            int line = _source.GetLineOf(elseOffset);

            if (_source.GetLineOf(branchEnd) != line || _splitLines.Contains(line))
                return;

            _splitLines.Add(line);
            Violation violation = Add(line, "F006", Severity.Error, "'else' goes on its own line");
            violation.AttachSplit(line, elseOffset - _source.LineStarts[line], GetIndent(_source.GetLineOf(owner)));
        }

        private string GetIndent(int line)
        {
            string raw = _source.Lines[line];
            return raw.Substring(0, HeaderParser.SkipWhitespace(raw, 0));
        }

        private void CheckBranches(Statement statement)
        {
            if (statement.Branches.Contains(true) == false || statement.Branches.Contains(false) == false)
                return;

            Add(statement.StartLine, "F004", Severity.Error, "if/else branches must all use braces or none");
        }

        private void CheckNesting(Statement statement, int offset)
        {
            if (statement.Keyword != "if")
                return;

            int depth = 1;

            foreach (KeyValuePair<int, int> block in _ifBlocks)
            {
                if (block.Key < offset && offset < block.Value)
                    depth++;
            }

            _ifBlocks.AddRange(statement.Blocks);

            if (depth <= _config.MaxIfNesting)
                return;

            Add(statement.StartLine, "F005", Severity.Warning, "if nesting depth " + depth + ": flatten with guard clauses (early return/continue)");
        }

        private void CheckBlankBefore(Statement statement)
        {
            int above = statement.StartLine - 1;

            while (above >= 0 && _source.IsCommentOnly(above))
            {
                above--;
            }

            bool isSeparatedAbove = above < 0 || _source.IsBlank(above) || _source.IsDirective(above);

            if (isSeparatedAbove || _reportedGaps.Contains(above))
                return;

            string previous = _source.Clean[above].Trim();

            if (previous.EndsWith("{", StringComparison.Ordinal) || previous.EndsWith(":", StringComparison.Ordinal))
                return;

            _reportedGaps.Add(above);
            Violation violation = Add(statement.StartLine, "F002", Severity.Error, "blank line required before '" + statement.Keyword + "'");
            violation.AttachFix(FixKind.InsertBlankLine, above + 1, 1);
        }

        private void CheckBlankAfter(Statement statement, int endLine)
        {
            int below = endLine + 1;

            bool isSeparatedBelow = below >= _source.Lines.Length || _source.IsBlank(below) || _source.IsDirective(below);

            if (isSeparatedBelow || _reportedGaps.Contains(endLine))
                return;

            if (_source.Clean[below].TrimStart().StartsWith("}", StringComparison.Ordinal))
                return;

            _reportedGaps.Add(endLine);
            Violation violation = Add(below, "F003", Severity.Error, "blank line required after '" + statement.Keyword + "' statement");
            violation.AttachFix(FixKind.InsertBlankLine, endLine + 1, 1);
        }

        private Violation Add(int line, string rule, Severity severity, string message)
        {
            Violation violation = new Violation(_source.Path, line + 1, rule, severity, message);
            _violations.Add(violation);
            return violation;
        }
    }
}
