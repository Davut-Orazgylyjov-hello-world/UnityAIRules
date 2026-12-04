using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class LoopChecker
    {
        private sealed class Span
        {
            public Span(int start, int bodyStart, int end)
            {
                Start = start;
                BodyStart = bodyStart;
                End = end;
            }

            public int Start { get; }

            public int BodyStart { get; }

            public int End { get; }

            public bool Contains(int offset)
            {
                return BodyStart <= offset && offset <= End;
            }
        }

        private const string NestedRule = "F009";
        private const string SearchRule = "F010";
        private const string NestedMessage = "loop inside a loop: extract the inner loop into a method or a local function, or replace the search with a Dictionary, HashSet or ToLookup built before the outer loop";
        private const string SearchMessage = "search with a predicate inside a loop scans the collection on every pass: if it looks up matching items, build a Dictionary, HashSet or ToLookup before the loop";

        private static readonly Regex KeywordRegex = new Regex(@"(?<![\w.@])(?:for|foreach|while|do)\b", RegexOptions.Compiled);

        private static readonly Regex ForEachCallRegex = new Regex(@"\.\s*ForEach\s*\(", RegexOptions.Compiled);

        private static readonly Regex SearchRegex = new Regex(
            @"\.\s*(?:Any|All|First|FirstOrDefault|Last|LastOrDefault|Single|SingleOrDefault|Where|Count|Find|FindAll|FindIndex|FindLast|FindLastIndex|Exists|TrueForAll)\s*\(\s*(?:@?\w+|\([^()]*\))\s*=>",
            RegexOptions.Compiled);

        private static readonly Regex FunctionRegex = new Regex(
            @"^\s*(?:(?:static|async|unsafe|extern)\s+)*(?<type>[\w.<>\[\],?]+)\s+(?<name>@?[A-Za-z_]\w*)\s*(?:<[\w\s,.<>\[\]?]*>)?\s*\(",
            RegexOptions.Compiled);

        private static readonly HashSet<string> HeaderWords = new HashSet<string>
        {
            "for", "foreach", "while", "lock", "using", "fixed", "switch",
        };

        private static readonly HashSet<string> StatementWords = new HashSet<string>
        {
            "if", "for", "foreach", "while", "switch", "using", "lock", "fixed", "catch", "return", "new", "await", "throw",
            "else", "nameof", "typeof", "sizeof", "default", "when", "yield", "case", "in", "is", "as", "out", "ref",
        };

        private readonly SourceText _source;
        private readonly List<Violation> _violations;
        private readonly string _text;
        private readonly List<Span> _loops = new List<Span>();
        private readonly List<Span> _functions = new List<Span>();
        private readonly HashSet<int> _doTails = new HashSet<int>();
        private readonly HashSet<int> _scannedLines = new HashSet<int>();

        public LoopChecker(SourceText source, List<Violation> violations)
        {
            _source = source;
            _violations = violations;
            _text = source.CleanText;
        }

        public void Check()
        {
            FindLoops();
            FindForEachCalls();

            if (_loops.Count == 0)
                return;

            FindFunctions();

            foreach (Span loop in _loops)
            {
                ReportNesting(loop);
            }

            foreach (Match match in SearchRegex.Matches(_text))
            {
                ReportSearch(match.Index);
            }
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private void FindLoops()
        {
            foreach (Match match in KeywordRegex.Matches(_text))
            {
                if (_doTails.Contains(match.Index))
                    continue;

                AddLoop(match.Index, match.Value);
            }
        }

        private void AddLoop(int start, string keyword)
        {
            if (keyword == "do")
            {
                AddDoLoop(start);
                return;
            }

            int open = SkipWhitespace(start + keyword.Length);

            if (open >= _text.Length || _text[open] != '(')
                return;

            int close = HeaderParser.MatchClose(_text, open);

            if (close < 0)
                return;

            int end = FindStatementEnd(close + 1);

            if (end >= 0)
                _loops.Add(new Span(start, close + 1, end));
        }

        private void AddDoLoop(int start)
        {
            int end = FindDoEnd(start + 2);

            if (end >= 0)
                _loops.Add(new Span(start, start + 2, end));
        }

        private void FindForEachCalls()
        {
            foreach (Match match in ForEachCallRegex.Matches(_text))
            {
                int open = match.Index + match.Length - 1;
                int close = HeaderParser.MatchClose(_text, open);

                if (close >= 0)
                    _loops.Add(new Span(match.Index, open, close));
            }
        }

        private void FindFunctions()
        {
            foreach (Span loop in _loops)
            {
                FindFunctionsInside(loop);
            }
        }

        private void FindFunctionsInside(Span loop)
        {
            int last = _source.GetLineOf(loop.End);

            for (int line = _source.GetLineOf(loop.BodyStart); line <= last; line++)
            {
                if (_scannedLines.Add(line))
                    AddFunction(line);
            }
        }

        private void AddFunction(int line)
        {
            string clean = _source.Clean[line];

            if (clean.IndexOf('(') < 0)
                return;

            Match match = FunctionRegex.Match(clean);
            bool isFunction = match.Success && StatementWords.Contains(match.Groups["type"].Value) == false && StatementWords.Contains(match.Groups["name"].Value) == false;

            if (isFunction == false)
                return;

            int start = _source.LineStarts[line] + match.Index;
            int close = HeaderParser.MatchClose(_text, start + match.Length - 1);
            int body = close < 0 ? -1 : FindFunctionBody(close + 1);

            if (body < 0)
                return;

            int end = _text[body] == '{' ? HeaderParser.MatchClose(_text, body) : FindSemicolon(body + 2);

            if (end >= 0)
                _functions.Add(new Span(start, body, end));
        }

        private int FindFunctionBody(int offset)
        {
            int position = SkipWhitespace(offset);

            if (ReadWord(position) == "where")
                position = FindConstraintsEnd(position);

            if (position >= _text.Length)
                return -1;

            if (_text[position] == '{')
                return position;

            return IsArrowAt(position) ? position : -1;
        }

        private bool IsConstraintText(int position)
        {
            return _text[position] != '{' && _text[position] != ';' && IsArrowAt(position) == false;
        }

        private int FindConstraintsEnd(int offset)
        {
            int position = offset;

            while (position < _text.Length && IsConstraintText(position))
            {
                position++;
            }

            return position;
        }

        private void ReportNesting(Span loop)
        {
            if (HasOuterLoop(loop) == false)
                return;

            int line = _source.GetLineOf(loop.Start);
            _violations.Add(new Violation(_source.Path, line + 1, NestedRule, Severity.Error, NestedMessage));
        }

        private void ReportSearch(int offset)
        {
            if (IsInsideLoop(offset) == false)
                return;

            int line = _source.GetLineOf(offset);
            _violations.Add(new Violation(_source.Path, line + 1, SearchRule, Severity.Warning, SearchMessage));
        }

        private bool HasOuterLoop(Span loop)
        {
            foreach (Span outer in _loops)
            {
                if (outer != loop && outer.Contains(loop.Start) && IsSeparated(outer, loop.Start) == false)
                    return true;
            }

            return false;
        }

        private bool IsInsideLoop(int offset)
        {
            foreach (Span loop in _loops)
            {
                if (loop.Contains(offset) && IsSeparated(loop, offset) == false)
                    return true;
            }

            return false;
        }

        private bool IsSeparated(Span outer, int offset)
        {
            foreach (Span function in _functions)
            {
                if (outer.BodyStart <= function.Start && function.Contains(offset))
                    return true;
            }

            return false;
        }

        private int FindStatementEnd(int offset)
        {
            int start = SkipWhitespace(offset);

            if (start >= _text.Length)
                return -1;

            if (_text[start] == '{')
                return HeaderParser.MatchClose(_text, start);

            string word = ReadWord(start);

            switch (word)
            {
                case "if":
                    return FindIfEnd(start + 2);
                case "do":
                    return FindDoEnd(start + 2);
                case "try":
                    return FindTryEnd(start + 3);
            }

            int open = SkipWhitespace(start + word.Length);
            bool hasHeader = HeaderWords.Contains(word) && open < _text.Length && _text[open] == '(';

            if (hasHeader == false)
                return FindSemicolon(start);

            int close = HeaderParser.MatchClose(_text, open);
            return close < 0 ? -1 : FindStatementEnd(close + 1);
        }

        private int FindIfEnd(int offset)
        {
            int open = SkipWhitespace(offset);

            if (open >= _text.Length || _text[open] != '(')
                return -1;

            int close = HeaderParser.MatchClose(_text, open);
            int end = close < 0 ? -1 : FindStatementEnd(close + 1);

            if (end < 0)
                return -1;

            int next = SkipWhitespace(end + 1);
            return ReadWord(next) == "else" ? FindStatementEnd(next + 4) : end;
        }

        private int FindDoEnd(int offset)
        {
            int bodyEnd = FindStatementEnd(offset);

            if (bodyEnd < 0)
                return -1;

            int tail = SkipWhitespace(bodyEnd + 1);

            if (ReadWord(tail) != "while")
                return bodyEnd;

            _doTails.Add(tail);
            int open = SkipWhitespace(tail + 5);
            int close = open < _text.Length && _text[open] == '(' ? HeaderParser.MatchClose(_text, open) : -1;
            return close < 0 ? bodyEnd : SkipWhitespace(close + 1);
        }

        private int FindTryEnd(int offset)
        {
            int end = FindStatementEnd(offset);
            int next = end < 0 ? -1 : SkipWhitespace(end + 1);

            while (next >= 0 && IsHandlerStart(next))
            {
                end = FindHandlerEnd(next);
                next = end < 0 ? -1 : SkipWhitespace(end + 1);
            }

            return end;
        }

        private bool IsHandlerStart(int offset)
        {
            string word = ReadWord(offset);
            return word == "catch" || word == "finally";
        }

        private int FindHandlerEnd(int offset)
        {
            string word = ReadWord(offset);
            int position = SkipWhitespace(offset + word.Length);

            if (position < _text.Length && _text[position] == '(')
                position = SkipWhitespace(HeaderParser.MatchClose(_text, position) + 1);

            if (ReadWord(position) == "when")
                position = SkipWhitespace(HeaderParser.MatchClose(_text, SkipWhitespace(position + 4)) + 1);

            return FindStatementEnd(position);
        }

        private int FindSemicolon(int start)
        {
            int depth = 0;

            for (int i = start; i < _text.Length; i++)
            {
                char c = _text[i];
                depth += c == '(' || c == '{' || c == '[' ? 1 : 0;
                depth -= c == ')' || c == '}' || c == ']' ? 1 : 0;

                if (depth < 0)
                    return i - 1;

                if (c == ';' && depth == 0)
                    return i;
            }

            return _text.Length - 1;
        }

        private bool IsArrowAt(int position)
        {
            return _text[position] == '=' && position + 1 < _text.Length && _text[position + 1] == '>';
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

            return offset < _text.Length ? _text.Substring(offset, end - offset) : string.Empty;
        }
    }
}
