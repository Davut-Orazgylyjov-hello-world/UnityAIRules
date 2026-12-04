using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class UnityUsageChecker
    {
        private static readonly Regex GetComponentRegex = new Regex(
            @"(?<![\w.])(?:(?:this|gameObject)\s*\.\s*)?GetComponent\s*<\s*([\w.]+)\s*>\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex RequiredTypeRegex = new Regex(@"typeof\s*\(\s*([\w.]+)\s*\)", RegexOptions.Compiled);

        private static readonly Regex UnityUsageRegex = new Regex(
            @"\b(Awake|Start|Update|FixedUpdate|LateUpdate|Reset|OnValidate|OnGUI|On[A-Z]\w*)\s*\(|\b(SerializeField|StartCoroutine|transform|gameObject|GetComponent\w*|Instantiate|Destroy|enabled)\b",
            RegexOptions.Compiled);

        private static readonly Regex PersistRegex = new Regex(@"\bDontDestroyOnLoad\s*\(", RegexOptions.Compiled);

        private static readonly HashSet<string> NumericTypes = new HashSet<string>
        {
            "int", "float", "double", "long", "short", "byte", "uint", "ulong", "ushort", "sbyte",
        };

        private readonly SourceText _source;
        private readonly ProjectIndex _index;
        private readonly List<Violation> _violations;

        public UnityUsageChecker(SourceText source, ProjectIndex index, List<Violation> violations)
        {
            _source = source;
            _index = index;
            _violations = violations;
        }

        public void Check(FileModel model)
        {
            foreach (TypeModel type in model.Types)
            {
                if (type.BodyStart < 0 || type.BodyEnd < type.BodyStart)
                    continue;

                CheckType(type, _source.CleanText.Substring(type.BodyStart, type.BodyEnd - type.BodyStart));
            }
        }

        private bool IsShownInInspector(TypeModel type)
        {
            if (type.HasBase("MonoBehaviour") || type.HasBase("ScriptableObject"))
                return true;

            return type.HasAttribute("Serializable") && _index.IsDataOnly(type.Name) == false;
        }

        private static bool IsUnlimitedNumber(FieldModel field)
        {
            return field.IsInspectorVisible && NumericTypes.Contains(field.TypeName) && HasRangeAttribute(field) == false;
        }

        private static bool IsMarker(string body)
        {
            return body.Trim('{', '}', ' ', '\t', '\r', '\n').Length == 0;
        }

        private static bool HasRangeAttribute(FieldModel field)
        {
            return field.HasAttribute("Range") || field.HasAttribute("Min");
        }

        private void CheckType(TypeModel type, string body)
        {
            CheckRanges(type);

            if (body.Contains("DontDestroyOnLoad"))
                CheckPersistence(type, body);

            if (type.HasBase("MonoBehaviour") == false)
                return;

            CheckRequiredComponents(type, body);
            CheckMonoBehaviourNeed(type, body);
        }

        private void CheckRanges(TypeModel type)
        {
            List<FieldModel> unlimited = type.Fields.FindAll(IsUnlimitedNumber);

            if (unlimited.Count == 0 || IsShownInInspector(type) == false)
                return;

            foreach (FieldModel field in unlimited)
            {
                AddWarning(field.Line, "U002", "inspector number '" + field.Name + "' has no [Range]/[Min]: add one if a wrong value can break the game");
            }
        }

        private void CheckPersistence(TypeModel type, string body)
        {
            bool isBootstrap = type.Name.Contains("Bootstrap") || _source.Path.Contains("Bootstrap");
            Match match = PersistRegex.Match(body);

            if (isBootstrap || match.Success == false)
                return;

            int line = _source.GetLineOf(type.BodyStart + match.Index);
            AddWarning(line + 1, "U004", "game-lifetime objects are created and initialized in Bootstrap, not in '" + type.Name + "'");
        }

        private void CheckRequiredComponents(TypeModel type, string body)
        {
            HashSet<string> known = new HashSet<string>();

            foreach (Match required in RequiredTypeRegex.Matches(type.Attributes))
            {
                known.Add(HeaderParser.GetLastSegment(required.Groups[1].Value));
            }

            foreach (Match match in GetComponentRegex.Matches(body))
            {
                string component = HeaderParser.GetLastSegment(match.Groups[1].Value);
                bool isSkipped = NameStyle.IsInterfaceName(component) || component.Length == 1 || known.Contains(component);

                if (isSkipped)
                    continue;

                known.Add(component);
                int line = _source.GetLineOf(type.BodyStart + match.Index);
                AddWarning(line + 1, "U001", "GetComponent<" + component + ">() on the same object: add [RequireComponent(typeof(" + component + "))] to '" + type.Name + "'");
            }
        }

        private void CheckMonoBehaviourNeed(TypeModel type, string body)
        {
            bool isBase = type.Modifiers.Contains("abstract") || type.Modifiers.Contains("partial");
            bool hasPublicState = type.Fields.Exists(field => field.IsInspectorVisible);

            if (isBase || hasPublicState || UnityUsageRegex.IsMatch(body))
                return;

            if (IsMarker(body) || _index.IsComponentInUse(type.Name))
                return;

            AddWarning(type.Line, "U003", "'" + type.Name + "' derives from MonoBehaviour but uses no Unity callbacks, coroutines or serialized fields: prefer a plain C# class");
        }

        private void AddWarning(int line, string rule, string message)
        {
            _violations.Add(new Violation(_source.Path, line, rule, Severity.Warning, message));
        }
    }
}
