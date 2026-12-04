using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal static class HeaderParser
    {
        private struct Nesting
        {
            private int _round;
            private int _square;
            private int _curly;
            private int _angle;

            public bool IsTopLevel
            {
                get { return IsOutsideBrackets && _angle == 0; }
            }

            private bool IsOutsideBrackets
            {
                get { return _round == 0 && _square == 0 && _curly == 0; }
            }

            public void Feed(string text, int index)
            {
                switch (text[index])
                {
                    case '(':
                        _round++;
                        break;
                    case ')':
                        _round = Decrease(_round);
                        break;
                    case '[':
                        _square++;
                        break;
                    case ']':
                        _square = Decrease(_square);
                        break;
                    case '{':
                        _curly++;
                        break;
                    case '}':
                        _curly = Decrease(_curly);
                        break;
                    case '<':
                        if (IsGenericOpen(text, index))
                            _angle++;

                        break;
                    case '>':
                        if (index == 0 || text[index - 1] != '=')
                            _angle = Decrease(_angle);

                        break;
                }
            }

            private static int Decrease(int depth)
            {
                return depth > 0 ? depth - 1 : 0;
            }

            private static bool IsGenericOpen(string text, int index)
            {
                int previous = index - 1;

                while (previous >= 0 && text[previous] == ' ')
                {
                    previous--;
                }

                return previous >= 0 && (char.IsLetterOrDigit(text[previous]) || text[previous] == '_');
            }
        }

        private const string AssignNeighbors = "=!<>+-*/%&|^?";

        private static readonly Regex IdentifierRegex = new Regex(@"^@?[A-Za-z_]\w*$", RegexOptions.Compiled);

        public static bool IsIdentifier(string text)
        {
            return IdentifierRegex.IsMatch(text);
        }

        public static int SkipWhitespace(string text, int index)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }

            return index;
        }

        public static string StripAttributes(string raw, out string attributes, out int start)
        {
            StringBuilder collected = new StringBuilder();
            int index = SkipWhitespace(raw, 0);

            while (index < raw.Length && raw[index] == '[')
            {
                int close = MatchClose(raw, index);

                if (close < 0)
                    break;

                collected.Append(raw, index, close - index + 1);
                index = SkipWhitespace(raw, close + 1);
            }

            attributes = collected.ToString();
            start = index;
            return raw.Substring(index).TrimEnd();
        }

        public static int MatchClose(string text, int open)
        {
            char opening = text[open];
            char closing = GetClosingFor(opening);
            int depth = 0;

            for (int i = open; i < text.Length; i++)
            {
                char c = text[i];

                if (c == opening)
                    depth++;

                if (c == closing)
                    depth--;

                if (depth == 0)
                    return i;
            }

            return -1;
        }

        public static int FindTopLevel(string text, char target)
        {
            Nesting nesting = default;

            for (int i = 0; i < text.Length; i++)
            {
                if (nesting.IsTopLevel && text[i] == target)
                    return i;

                nesting.Feed(text, i);
            }

            return -1;
        }

        public static int FindArrow(string text)
        {
            Nesting nesting = default;

            for (int i = 0; i < text.Length - 1; i++)
            {
                if (nesting.IsTopLevel && text[i] == '=' && text[i + 1] == '>')
                    return i;

                nesting.Feed(text, i);
            }

            return -1;
        }

        public static int FindAssign(string text)
        {
            Nesting nesting = default;

            for (int i = 0; i < text.Length; i++)
            {
                if (nesting.IsTopLevel && IsPlainAssign(text, i))
                    return i;

                nesting.Feed(text, i);
            }

            return -1;
        }

        public static string CutAtAssign(string text)
        {
            int assign = FindAssign(text);
            return assign >= 0 ? text.Substring(0, assign) : text;
        }

        public static List<string> SplitTopLevel(string text, char separator)
        {
            List<string> parts = new List<string>();
            Nesting nesting = default;
            int start = 0;

            for (int i = 0; i < text.Length; i++)
            {
                if (nesting.IsTopLevel && text[i] == separator)
                {
                    parts.Add(text.Substring(start, i - start));
                    start = i + 1;
                    continue;
                }

                nesting.Feed(text, i);
            }

            parts.Add(text.Substring(start));
            return parts;
        }

        public static List<string> SplitTokens(string text)
        {
            List<string> tokens = new List<string>();
            Nesting nesting = default;
            int start = -1;

            for (int i = 0; i < text.Length; i++)
            {
                bool isSeparator = nesting.IsTopLevel && char.IsWhiteSpace(text[i]);

                if (isSeparator && start >= 0)
                {
                    tokens.Add(text.Substring(start, i - start));
                    start = -1;
                }

                if (isSeparator == false && start < 0)
                    start = i;

                nesting.Feed(text, i);
            }

            if (start >= 0)
                tokens.Add(text.Substring(start));

            return tokens;
        }

        public static string StripGeneric(string name)
        {
            int angle = name.IndexOf('<');
            return angle > 0 ? name.Substring(0, angle) : name;
        }

        public static string GetLastSegment(string name)
        {
            int dot = name.LastIndexOf('.');
            return dot >= 0 ? name.Substring(dot + 1) : name;
        }

        private static bool IsPlainAssign(string text, int index)
        {
            if (text[index] != '=')
                return false;

            char next = index + 1 < text.Length ? text[index + 1] : ' ';

            if (next == '=' || next == '>')
                return false;

            char previous = index > 0 ? text[index - 1] : ' ';
            return AssignNeighbors.IndexOf(previous) < 0;
        }

        private static char GetClosingFor(char opening)
        {
            switch (opening)
            {
                case '(':
                    return ')';
                case '[':
                    return ']';
                case '{':
                    return '}';
                default:
                    return '>';
            }
        }
    }
}
