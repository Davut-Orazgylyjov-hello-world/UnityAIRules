using System;
using System.Collections.Generic;
using System.IO;

namespace DayZeroStudio.UnityAIRules.Core
{
    public sealed class ProjectIndex
    {
        public static readonly ProjectIndex Empty = new ProjectIndex(string.Empty, new List<string>());

        private readonly string _projectRoot;
        private readonly List<string> _scripts;
        private readonly Dictionary<string, bool> _componentAnswers = new Dictionary<string, bool>();
        private List<string> _texts;
        private int _zenjectAnswer = -1;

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
