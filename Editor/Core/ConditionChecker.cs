using System;
using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class ConditionChecker
    {
        private const string ConditionRule = "F012";
        private const int MaxChecks = 3;

        private static readonly HashSet<string> ControlKeywords = new HashSet<string>
        {
            "if", "while", "for", "foreach", "switch", "using", "lock", "catch", "when", "fixed",
        };

        private static readonly HashSet<string> GroupingKeywords = new HashSet<string>
        {
            "return", "await", "throw", "in", "is", "and", "or", "not", "case", "yield", "where", "select", "let", "on", "equals", "by",
        };

        private readonly SourceText _source;
        private readonly List<Violation> _violations;
        private readonly string _text;

        public ConditionChecker(SourceText source, List<Violation> violations)
        {
            _source = source;
            _violations = violations;
            _text = WithoutDirectives(source);
        }

        public void Check()
        {
            Stack<Frame> frames = new Stack<Frame>();
            frames.Push(new Frame(new Chain(), false));
            int index = 0;

            while (index < _text.Length)
            {
                index = Step(frames, index);
            }

            Finish(frames.Peek().Chain);
        }

        private static string WithoutDirectives(SourceText source)
        {
            char[] text = source.CleanText.ToCharArray();

            for (int line = 0; line < source.LineStarts.Length; line++)
            {
                if (source.IsDirective(line))
                    Blank(text, source, line);
            }

            return new string(text);
        }

        private static void Blank(char[] text, SourceText source, int line)
        {
            int end = line + 1 < source.LineStarts.Length ? source.LineStarts[line + 1] - 1 : text.Length;

            for (int index = source.LineStarts[line]; index < end; index++)
            {
                text[index] = ' ';
            }
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private int Step(Stack<Frame> frames, int index)
        {
            char c = _text[index];
            char next = index + 1 < _text.Length ? _text[index + 1] : '\0';
            Frame frame = frames.Peek();
            int operatorLength = ReadOperator(index, c, next);

            if (operatorLength > 0)
                return index + operatorLength;

            if (IsLogicalOperator(c, next))
            {
                frame.Chain.Add(index);
                return index + 2;
            }

            if ("([{".IndexOf(c) >= 0)
            {
                frames.Push(Open(c, index, frame));
                return index + 1;
            }

            if (")]}".IndexOf(c) >= 0)
            {
                Close(frames);
                return index + 1;
            }

            if (IsSeparator(c))
                Split(frame);

            return index + (c == '=' && next == '>' ? 2 : 1);
        }

        private int ReadOperator(int index, char c, char next)
        {
            bool isComparison = next == '=' && "=!<>".IndexOf(c) >= 0;

            if (isComparison || c == '?' && next == '?')
                return 2;

            return c == '?' && IsTernary(index) == false ? 1 : 0;
        }

        private bool IsTernary(int index)
        {
            bool hasSpaceBefore = index > 0 && char.IsWhiteSpace(_text[index - 1]);
            return hasSpaceBefore && index + 1 < _text.Length && char.IsWhiteSpace(_text[index + 1]);
        }

        private static bool IsLogicalOperator(char c, char next)
        {
            return c == next && (c == '&' || c == '|');
        }

        private static bool IsSeparator(char c)
        {
            return ";,:?=".IndexOf(c) >= 0;
        }

        private Frame Open(char c, int index, Frame parent)
        {
            if (c == '(' && IsGrouping(index))
                return new Frame(parent.Chain, true);

            return new Frame(new Chain(), false);
        }

        private bool IsGrouping(int index)
        {
            int previous = index - 1;

            while (previous >= 0 && char.IsWhiteSpace(_text[previous]))
            {
                previous--;
            }

            if (previous < 0)
                return true;

            char c = _text[previous];

            if (IsWordChar(c))
                return GroupingKeywords.Contains(ReadWordEndingAt(previous));

            return ")]>".IndexOf(c) < 0;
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

        private void Close(Stack<Frame> frames)
        {
            if (frames.Count == 1)
                return;

            Frame frame = frames.Pop();

            if (frame.IsShared == false)
                Finish(frame.Chain);
        }

        private void Split(Frame frame)
        {
            if (frame.IsShared == false)
                Finish(frame.Chain);

            frame.Detach();
        }

        private void Finish(Chain chain)
        {
            if (chain.Operators < MaxChecks)
                return;

            int line = _source.GetLineOf(chain.FirstOperator);
            string message = "condition has " + (chain.Operators + 1) + " checks: keep at most " + MaxChecks + ", give groups of checks names (bool variables or methods)";
            _violations.Add(new Violation(_source.Path, line + 1, ConditionRule, Severity.Error, message));
        }

        private sealed class Chain
        {
            public int Operators { get; private set; }

            public int FirstOperator { get; private set; } = -1;

            public void Add(int index)
            {
                if (Operators == 0)
                    FirstOperator = index;

                Operators++;
            }
        }

        private sealed class Frame
        {
            public Frame(Chain chain, bool isShared)
            {
                Chain = chain;
                IsShared = isShared;
            }

            public Chain Chain { get; private set; }

            public bool IsShared { get; private set; }

            public void Detach()
            {
                Chain = new Chain();
                IsShared = false;
            }
        }
    }
}
