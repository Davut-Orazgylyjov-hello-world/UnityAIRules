using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class ZenjectUsageChecker
    {
        private const string OptionalRule = "Z001";
        private const string OptionalMessage = "optional injection is forbidden, it hides a missing binding: make the dependency required and add the binding to the installer";
        private const string DefaultRule = "Z002";
        private const string InjectDefaultMessage = "injected parameter with a default value is optional injection: remove the default and add the binding to the installer";
        private const string ConstructorDefaultMessage = "constructor parameter of an interface type has a default value: if Zenject creates this class, it is optional injection, remove the default and add the binding";

        private static readonly Regex OptionalRegex = new Regex(
            @"\bInjectOptional(?:Attribute)?\b|\bInject\w*\s*\([^()]*\bOptional\s*=\s*true\b",
            RegexOptions.Compiled);

        private static readonly Regex InjectRegex = new Regex(@"\[\s*Inject\s*\]", RegexOptions.Compiled);

        private static readonly Regex DefaultValueRegex = new Regex(@"=(?!>)", RegexOptions.Compiled);

        private static readonly Regex InterfaceParameterRegex = new Regex(@"^\s*(?:\[[^\]]*\]\s*)*I[A-Z]\w*(?:<[^>]*>)?\??\s+@?\w+\s*=(?!>)", RegexOptions.Compiled);

        private readonly SourceText _source;
        private readonly ProjectIndex _index;
        private readonly List<Violation> _violations;
        private readonly string _text;

        public ZenjectUsageChecker(SourceText source, ProjectIndex index, List<Violation> violations)
        {
            _source = source;
            _index = index;
            _violations = violations;
            _text = source.CleanText;
        }

        public void Check(FileModel model)
        {
            CheckOptionalInjection();
            CheckInjectDefaults();
            CheckConstructorDefaults(model);
        }

        private void CheckOptionalInjection()
        {
            int reported = -1;

            foreach (Match match in OptionalRegex.Matches(_text))
            {
                int line = _source.GetLineOf(match.Index);

                if (line == reported)
                    continue;

                reported = line;
                _violations.Add(new Violation(_source.Path, line + 1, OptionalRule, Severity.Error, OptionalMessage));
            }
        }

        private void CheckInjectDefaults()
        {
            foreach (Match match in InjectRegex.Matches(_text))
            {
                string parameters = ReadParameters(match.Index + match.Length);

                if (parameters != null && DefaultValueRegex.IsMatch(parameters))
                    Add(match.Index, Severity.Error, InjectDefaultMessage);
            }
        }

        private void CheckConstructorDefaults(FileModel model)
        {
            foreach (TypeModel type in model.Types)
            {
                CheckConstructors(type);
            }
        }

        private void CheckConstructors(TypeModel type)
        {
            foreach (MethodModel method in type.Methods)
            {
                if (method.IsConstructor == false || method.HasAttribute("Inject"))
                    continue;

                int start = _source.LineStarts[method.Line - 1];
                string parameters = ReadParameters(start);

                if (parameters != null && HasInterfaceDefault(parameters) && _index.IsZenjectProject())
                    Add(start, Severity.Warning, ConstructorDefaultMessage);
            }
        }

        private bool HasInterfaceDefault(string parameters)
        {
            foreach (string parameter in HeaderParser.SplitTopLevel(parameters, ','))
            {
                if (InterfaceParameterRegex.IsMatch(parameter))
                    return true;
            }

            return false;
        }

        private string ReadParameters(int offset)
        {
            int open = FindParameterList(offset);

            if (open < 0)
                return null;

            int close = HeaderParser.MatchClose(_text, open);
            return close < 0 ? null : _text.Substring(open + 1, close - open - 1);
        }

        private int FindParameterList(int offset)
        {
            for (int i = offset; i < _text.Length; i++)
            {
                char c = _text[i];

                if (c == '[')
                    i = HeaderParser.MatchClose(_text, i);

                if (i < 0 || c == ';' || c == '{' || c == '=')
                    return -1;

                if (c == '(')
                    return i;
            }

            return -1;
        }

        private void Add(int offset, Severity severity, string message)
        {
            int line = _source.GetLineOf(offset);
            _violations.Add(new Violation(_source.Path, line + 1, DefaultRule, severity, message));
        }
    }
}
