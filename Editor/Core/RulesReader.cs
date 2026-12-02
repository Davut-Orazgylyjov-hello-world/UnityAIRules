using System;
using System.Collections.Generic;
using System.IO;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class RulesReader
    {
        public const string BeginMarker = "<!-- unity-ai-rules:begin -->";
        public const string EndMarker = "<!-- unity-ai-rules:end -->";
        public const string AgentsFile = "AGENTS.md";

        private static readonly char[] PathSeparators = { '/', '\\' };

        public static CommandResult Read(string projectRoot, string topic)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(topic, nameof(topic));

            if (topic.Length > 0)
                return ReadTopic(projectRoot, topic);

            string path = Path.Combine(projectRoot, AgentsFile);

            if (File.Exists(path) == false)
                return new CommandResult(2, AgentsFile + " not found: run 'sync' in Unity (Tools/AI Rules/Sync Rules To Project)");

            string text = File.ReadAllText(path).Replace(BeginMarker, string.Empty).Replace(EndMarker, string.Empty);
            return new CommandResult(0, text.Trim());
        }

        private static CommandResult ReadTopic(string projectRoot, string topic)
        {
            string folder = Path.Combine(projectRoot, RulesConfig.FolderName);
            string name = topic.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? topic.Substring(0, topic.Length - 3) : topic;
            string path = Path.Combine(folder, name + ".md");

            if (Directory.Exists(folder) == false)
                return new CommandResult(2, "No rule files found: run 'sync' in Unity");

            bool isPlainName = name.IndexOfAny(PathSeparators) < 0 && name.Contains("..") == false;

            if (isPlainName && File.Exists(path))
                return new CommandResult(0, File.ReadAllText(path).Trim());

            List<string> topics = new List<string>();

            foreach (string file in Directory.GetFiles(folder, "*.md"))
            {
                topics.Add(Path.GetFileNameWithoutExtension(file));
            }

            return new CommandResult(2, "Unknown topic '" + topic + "'. Topics: " + string.Join(", ", topics));
        }
    }
}
