using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class NameStyle
    {
        private static readonly Regex PascalRegex = new Regex("^[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);
        private static readonly Regex CamelRegex = new Regex("^[a-z][A-Za-z0-9]*$", RegexOptions.Compiled);
        private static readonly Regex UnderscoreCamelRegex = new Regex("^_[a-z][A-Za-z0-9]*$", RegexOptions.Compiled);
        private static readonly Regex InterfaceRegex = new Regex("^I[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);

        private static readonly string[] QuestionPrefixes =
        {
            "Is", "Has", "Have", "Can", "Should", "Was", "Were", "Will", "Are", "Does", "Did", "Do", "Needs", "Need",
            "Contains", "Exists", "Equals", "Try", "Any", "All", "Allows", "Supports", "Must", "Matches", "MoveNext",
        };

        public static bool IsPascal(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return PascalRegex.IsMatch(name);
        }

        public static bool IsCamel(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return CamelRegex.IsMatch(name);
        }

        public static bool IsUnderscoreCamel(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return UnderscoreCamelRegex.IsMatch(name);
        }

        public static bool IsInterfaceName(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return InterfaceRegex.IsMatch(name);
        }

        public static bool IsQuestion(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            foreach (string prefix in QuestionPrefixes)
            {
                if (HasWordPrefix(name, prefix))
                    return true;
            }

            return false;
        }

        public static string ConvertToPascal(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            StringBuilder builder = new StringBuilder();

            foreach (string word in SplitWords(name))
            {
                builder.Append(char.ToUpperInvariant(word[0]));
                builder.Append(word, 1, word.Length - 1);
            }

            return builder.ToString();
        }

        public static string ConvertToCamel(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            string pascal = ConvertToPascal(name);

            if (pascal.Length == 0)
                return pascal;

            int upperRun = 0;

            while (upperRun < pascal.Length && char.IsUpper(pascal[upperRun]))
            {
                upperRun++;
            }

            int lowerCount = upperRun <= 1 || upperRun == pascal.Length ? upperRun : upperRun - 1;

            if (lowerCount == 0)
                return pascal;

            return pascal.Substring(0, lowerCount).ToLowerInvariant() + pascal.Substring(lowerCount);
        }

        public static string ConvertToUnderscoreCamel(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return "_" + ConvertToCamel(name);
        }

        public static string ConvertToIdentifier(string text)
        {
            Guard.RequireNotNull(text, nameof(text));

            StringBuilder builder = new StringBuilder();
            bool upperNext = true;

            foreach (char c in text)
            {
                if (char.IsLetterOrDigit(c) == false)
                {
                    upperNext = true;
                    continue;
                }

                builder.Append(upperNext ? char.ToUpperInvariant(c) : c);
                upperNext = false;
            }

            if (builder.Length > 0 && char.IsDigit(builder[0]))
                builder.Insert(0, 'N');

            return builder.ToString();
        }

        private static bool HasWordPrefix(string name, string prefix)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal) == false)
                return false;

            if (name.Length == prefix.Length)
                return true;

            char next = name[prefix.Length];
            return char.IsUpper(next) || char.IsDigit(next);
        }

        private static List<string> SplitWords(string name)
        {
            string trimmed = name.TrimStart('@');

            if (trimmed.Length > 2 && trimmed[1] == '_' && (trimmed[0] == 'm' || trimmed[0] == 's' || trimmed[0] == 'k'))
            {
                trimmed = trimmed.Substring(2);
            }

            List<string> words = new List<string>();

            foreach (string part in trimmed.Split('_'))
            {
                if (part.Length > 0)
                    words.Add(part);
            }

            return words;
        }
    }
}
