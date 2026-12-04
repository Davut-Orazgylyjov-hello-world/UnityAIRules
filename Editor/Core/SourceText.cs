using System;
using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    public sealed class SourceText
    {
        private readonly bool[] _commentOnly;
        private readonly bool[] _insideLiteral;
        private readonly bool[] _directive;

        private SourceText(string path, string[] lines, string cleanText, bool[] commentOnly, bool[] insideLiteral, bool[] directive, IReadOnlyList<int> commentStarts)
        {
            Path = path;
            Lines = lines;
            CleanText = cleanText;
            Clean = cleanText.Split('\n');
            LineStarts = BuildLineStarts(cleanText, lines.Length);
            _commentOnly = commentOnly;
            _insideLiteral = insideLiteral;
            _directive = directive;
            CommentStarts = commentStarts;
        }

        public string Path { get; }

        public string[] Lines { get; }

        public string[] Clean { get; }

        public string CleanText { get; }

        public int[] LineStarts { get; }

        public IReadOnlyList<int> CommentStarts { get; }

        public static SourceText Parse(string path, string text)
        {
            Guard.RequireNotNull(path, nameof(path));
            Guard.RequireNotNull(text, nameof(text));

            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');

            if (normalized.Length > 0 && normalized[0] == '\uFEFF')
                normalized = normalized.Substring(1);

            string[] lines = normalized.Split('\n');
            LiteralStripper stripper = new LiteralStripper(normalized, lines.Length);
            stripper.Run();
            char[] clean = stripper.Clean;
            bool[] commentOnly = new bool[lines.Length];
            bool[] directive = new bool[lines.Length];
            int offset = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                int length = lines[i].Length;
                string cleanLine = new string(clean, offset, length).Trim();
                commentOnly[i] = stripper.HasComment[i] && cleanLine.Length == 0;
                directive[i] = cleanLine.Length > 0 && cleanLine[0] == '#';

                if (directive[i])
                    Array.Fill(clean, ' ', offset, length);

                offset += length + 1;
            }

            return new SourceText(path, lines, new string(clean), commentOnly, stripper.InsideLiteral, directive, stripper.CommentStarts);
        }

        public bool IsBlank(int line)
        {
            return Lines[line].Trim().Length == 0;
        }

        public bool IsCommentOnly(int line)
        {
            return _commentOnly[line];
        }

        public bool IsInsideLiteral(int line)
        {
            return _insideLiteral[line];
        }

        public bool IsDirective(int line)
        {
            return _directive[line];
        }

        public int GetLineOf(int offset)
        {
            int low = 0;
            int high = LineStarts.Length - 1;

            while (low < high)
            {
                int middle = (low + high + 1) / 2;

                if (LineStarts[middle] <= offset)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return low;
        }

        private static int[] BuildLineStarts(string text, int lineCount)
        {
            int[] starts = new int[lineCount];
            int line = 1;

            for (int i = 0; i < text.Length && line < lineCount; i++)
            {
                if (text[i] != '\n')
                    continue;

                starts[line] = i + 1;
                line++;
            }

            return starts;
        }
    }
}
