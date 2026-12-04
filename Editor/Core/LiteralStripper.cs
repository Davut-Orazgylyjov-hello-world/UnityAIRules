using System;
using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class LiteralStripper
    {
        private enum State
        {
            Code,
            LineComment,
            BlockComment,
            String,
            Verbatim,
            Raw,
        }

        private const int MaxCharLiteralLength = 10;

        private readonly string _text;
        private State _state = State.Code;
        private int _index;
        private int _line;
        private int _rawQuotes;

        public LiteralStripper(string text, int lineCount)
        {
            _text = text;
            Clean = text.ToCharArray();
            HasComment = new bool[lineCount];
            InsideLiteral = new bool[lineCount];
        }

        public char[] Clean { get; }

        public bool[] HasComment { get; }

        public bool[] InsideLiteral { get; }

        public List<int> CommentStarts { get; } = new List<int>();

        public void Run()
        {
            while (_index < _text.Length)
            {
                Step();
            }
        }

        private void Step()
        {
            char c = _text[_index];

            if (c == '\n')
            {
                StepNewLine();
                return;
            }

            switch (_state)
            {
                case State.Code:
                    StepCode(c);
                    break;
                case State.LineComment:
                    Erase(1);
                    break;
                case State.BlockComment:
                    StepBlockComment(c);
                    break;
                case State.String:
                    StepString(c);
                    break;
                case State.Verbatim:
                    StepVerbatim(c);
                    break;
                case State.Raw:
                    StepRaw(c);
                    break;
            }
        }

        private void StepNewLine()
        {
            _line++;

            if (_state == State.LineComment || _state == State.String)
                _state = State.Code;

            if (_line < InsideLiteral.Length)
            {
                InsideLiteral[_line] = _state != State.Code;
                HasComment[_line] = _state == State.BlockComment;
            }

            _index++;
        }

        private void StepCode(char c)
        {
            if (c == '/' && Peek(1) == '/')
            {
                BeginComment(State.LineComment);
                return;
            }

            if (c == '/' && Peek(1) == '*')
            {
                BeginComment(State.BlockComment);
                return;
            }

            if (c == '"')
            {
                BeginString();
                return;
            }

            if (c == '\'')
            {
                SkipCharLiteral();
                return;
            }

            _index++;
        }

        private void BeginComment(State state)
        {
            _state = state;
            HasComment[_line] = true;
            CommentStarts.Add(_line);
            Erase(2);
        }

        private void BeginString()
        {
            int quotes = CountQuotes();

            if (quotes >= 3)
            {
                _state = State.Raw;
                _rawQuotes = quotes;
                _index += quotes;
                return;
            }

            bool verbatim = Peek(-1) == '@' || (Peek(-1) == '$' && Peek(-2) == '@');
            _state = verbatim ? State.Verbatim : State.String;
            _index++;
        }

        private void StepBlockComment(char c)
        {
            if (c == '*' && Peek(1) == '/')
            {
                Erase(2);
                _state = State.Code;
                return;
            }

            Erase(1);
        }

        private void StepString(char c)
        {
            if (c == '\\')
            {
                Erase(2);
                return;
            }

            if (c == '"')
            {
                _state = State.Code;
                _index++;
                return;
            }

            Erase(1);
        }

        private void StepVerbatim(char c)
        {
            if (c == '"' && Peek(1) == '"')
            {
                Erase(2);
                return;
            }

            if (c == '"')
            {
                _state = State.Code;
                _index++;
                return;
            }

            Erase(1);
        }

        private void StepRaw(char c)
        {
            if (c != '"')
            {
                Erase(1);
                return;
            }

            int quotes = CountQuotes();

            if (quotes >= _rawQuotes)
            {
                _state = State.Code;
                _index += quotes;
                return;
            }

            Erase(quotes);
        }

        private void SkipCharLiteral()
        {
            int end = FindCharLiteralEnd();

            if (end < 0)
            {
                _index++;
                return;
            }

            for (int i = _index + 1; i < end; i++)
            {
                Clean[i] = ' ';
            }

            _index = end + 1;
        }

        private int FindCharLiteralEnd()
        {
            int start = _index + 1;

            if (start >= _text.Length || _text[start] == '\'' || _text[start] == '\n')
                return -1;

            int position = _text[start] == '\\' ? start + 2 : start + 1;
            int limit = Math.Min(_text.Length, _index + MaxCharLiteralLength);

            while (position < limit)
            {
                char c = _text[position];

                if (c == '\'')
                    return position;

                if (c == '\n')
                    return -1;

                position++;
            }

            return -1;
        }

        private int CountQuotes()
        {
            int count = 0;

            while (_index + count < _text.Length && _text[_index + count] == '"')
            {
                count++;
            }

            return count;
        }

        private char Peek(int delta)
        {
            int position = _index + delta;
            return position >= 0 && position < _text.Length ? _text[position] : '\0';
        }

        private void Erase(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_index >= _text.Length || _text[_index] == '\n')
                    return;

                Clean[_index] = ' ';
                _index++;
            }
        }
    }
}
