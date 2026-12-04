using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    public sealed class ProjectIndex
    {
        public static readonly ProjectIndex Empty = new ProjectIndex(string.Empty, new List<string>());

        private static readonly string[] UnityObjectBases = { "MonoBehaviour", "ScriptableObject", "StateMachineBehaviour" };

        private static readonly Regex TypeNameRegex = new Regex(@"\w+", RegexOptions.Compiled);

        private readonly string _projectRoot;
        private readonly List<string> _scripts;
        private readonly Dictionary<string, bool> _componentAnswers = new Dictionary<string, bool>();
        private List<string> _texts;
        private int _zenjectAnswer = -1;
        private HashSet<string> _serializableTypes;
        private HashSet<string> _inspectorTypes;

        private ProjectIndex(string projectRoot, List<string> scripts)
        {
            _projectRoot = projectRoot;
            _scripts = scripts;
        }

        public static ProjectIndex Build(string projectRoot, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(config, nameof(config));

            return new ProjectIndex(projectRoot, ProjectFiles.FindScripts(projectRoot, "Assets", config));
        }

        public bool IsZenjectProject()
        {
            if (_zenjectAnswer < 0)
                _zenjectAnswer = ReadTexts().Exists(text => text.Contains("using Zenject")) ? 1 : 0;

            return _zenjectAnswer == 1;
        }

        public bool IsComponentInUse(string typeName)
        {
            Guard.RequireNotNull(typeName, nameof(typeName));

            if (_componentAnswers.TryGetValue(typeName, out bool known))
                return known;

            bool answer = ReadTexts().Exists(text => IsComponentReference(text, typeName));
            _componentAnswers[typeName] = answer;
            return answer;
        }

        public bool IsDataOnly(string typeName)
        {
            Guard.RequireNotNull(typeName, nameof(typeName));

            if (_scripts.Count == 0)
                return false;

            BuildInspectorTypes();
            return _serializableTypes.Contains(typeName) && _inspectorTypes.Contains(typeName) == false;
        }

        private static bool IsComponentReference(string text, string typeName)
        {
            bool isLookedUp = text.Contains("<" + typeName + ">") || text.Contains("out " + typeName + " ") || text.Contains("typeof(" + typeName + ")");
            return isLookedUp || HasInspectorReference(text, typeName);
        }

        private static bool HasInspectorReference(string text, string typeName)
        {
            int index = text.IndexOf(typeName + " ", StringComparison.Ordinal);

            while (index >= 0)
            {
                if (IsSerializedFieldLine(text, index))
                    return true;

                index = text.IndexOf(typeName + " ", index + typeName.Length, StringComparison.Ordinal);
            }

            return false;
        }

        private static bool IsSerializedFieldLine(string text, int index)
        {
            int start = text.LastIndexOf('\n', index) + 1;
            int end = text.IndexOf('\n', index);
            string line = (end < 0 ? text.Substring(start) : text.Substring(start, end - start)).Trim();
            bool isField = line.EndsWith(";", StringComparison.Ordinal) && line.IndexOf('(') < 0;
            return isField && (line.Contains("SerializeField") || line.StartsWith("public ", StringComparison.Ordinal));
        }

        private void BuildInspectorTypes()
        {
            if (_inspectorTypes != null)
                return;

            List<TypeModel> types = ReadTypes();
            HashSet<string> unityObjects = FindUnityObjects(types);
            List<TypeModel> serializable = types.FindAll(type => type.HasAttribute("Serializable") && unityObjects.Contains(type.Name) == false);
            Dictionary<string, List<TypeModel>> shownThrough = IndexByNameAndBases(serializable);
            Queue<string> reached = new Queue<string>();
            HashSet<string> visited = new HashSet<string>();
            _serializableTypes = new HashSet<string>(serializable.ConvertAll(type => type.Name));
            _inspectorTypes = new HashSet<string>();

            HashSet<string> projectTypes = new HashSet<string>(types.ConvertAll(type => type.Name));

            foreach (TypeModel type in types.FindAll(type => unityObjects.Contains(type.Name)))
            {
                EnqueueFieldTypes(type, reached);
            }

            foreach (TypeModel type in serializable.FindAll(type => HasExternalBaseClass(type, projectTypes)))
            {
                reached.Enqueue(type.Name);
            }

            while (reached.Count > 0)
            {
                string name = reached.Dequeue();

                if (visited.Add(name) && shownThrough.TryGetValue(name, out List<TypeModel> shown))
                    MarkShown(shown, reached);
            }
        }

        private void MarkShown(List<TypeModel> shown, Queue<string> reached)
        {
            foreach (TypeModel type in shown)
            {
                if (_inspectorTypes.Add(type.Name))
                    EnqueueFieldTypes(type, reached);
            }
        }

        private static bool HasExternalBaseClass(TypeModel type, HashSet<string> projectTypes)
        {
            return type.Bases.Exists(baseName => projectTypes.Contains(baseName) == false && NameStyle.IsInterfaceName(baseName) == false);
        }

        private static HashSet<string> FindUnityObjects(List<TypeModel> types)
        {
            HashSet<string> names = new HashSet<string>(UnityObjectBases);
            int known = 0;

            while (known != names.Count)
            {
                known = names.Count;
                AddDerived(types, names);
            }

            return names;
        }

        private static void AddDerived(List<TypeModel> types, HashSet<string> names)
        {
            foreach (TypeModel type in types)
            {
                if (type.Bases.Exists(names.Contains))
                    names.Add(type.Name);
            }
        }

        private static Dictionary<string, List<TypeModel>> IndexByNameAndBases(List<TypeModel> types)
        {
            Dictionary<string, List<TypeModel>> index = new Dictionary<string, List<TypeModel>>();

            foreach (TypeModel type in types)
            {
                AddUnderOwnAndBaseNames(index, type);
            }

            return index;
        }

        private static void AddUnderOwnAndBaseNames(Dictionary<string, List<TypeModel>> index, TypeModel type)
        {
            AddUnderName(index, type.Name, type);

            foreach (string baseName in type.Bases)
            {
                AddUnderName(index, baseName, type);
            }
        }

        private static void AddUnderName(Dictionary<string, List<TypeModel>> index, string name, TypeModel type)
        {
            if (index.TryGetValue(name, out List<TypeModel> list) == false)
            {
                list = new List<TypeModel>();
                index[name] = list;
            }

            list.Add(type);
        }

        private static void EnqueueFieldTypes(TypeModel type, Queue<string> reached)
        {
            foreach (FieldModel field in type.Fields)
            {
                if (field.IsInspectorVisible || field.HasAttribute("SerializeReference"))
                    EnqueueNames(field.TypeName, reached);
            }
        }

        private static void EnqueueNames(string typeName, Queue<string> reached)
        {
            foreach (Match match in TypeNameRegex.Matches(typeName))
            {
                reached.Enqueue(match.Value);
            }
        }

        private List<TypeModel> ReadTypes()
        {
            List<string> texts = ReadTexts();
            List<TypeModel> types = new List<TypeModel>();

            for (int index = 0; index < texts.Count; index++)
            {
                types.AddRange(new DeclarationScanner(SourceText.Parse(_scripts[index], texts[index])).Scan().Types);
            }

            return types;
        }

        private List<string> ReadTexts()
        {
            if (_texts != null)
                return _texts;

            _texts = new List<string>();

            foreach (string script in _scripts)
            {
                _texts.Add(File.ReadAllText(Path.Combine(_projectRoot, script)));
            }

            return _texts;
        }
    }
}
