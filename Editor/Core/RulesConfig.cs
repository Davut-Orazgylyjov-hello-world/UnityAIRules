using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DayZeroStudio.UnityAIRules.Core
{
    public sealed class RulesConfig
    {
        public const string FolderName = "AIRules";
        public const string FileName = "airules.config";

        private static readonly char[] ListSeparators = { ',' };

        public string RootNamespace { get; private set; } = string.Empty;

        public string SerializedPrivateFieldStyle { get; private set; } = "camelCase";

        public int MaxIfNesting { get; private set; } = 1;

        public bool RequireNamespace { get; private set; } = true;

        public string ScriptsRoot { get; private set; } = "Assets/_Scripts";

        public List<string> RootFolders { get; private set; } = new List<string>
        {
            "_Audio", "_Fonts", "_Input", "_Materials", "_Meshes", "_Prefabs", "_Scenes", "_Scripts", "_Sprites", "_Textures", "_Packs",
        };

        public List<string> AllowedRootFolders { get; private set; } = new List<string>
        {
            "Editor", "Plugins", "Resources", "StreamingAssets", "Gizmos", "Settings", "Editor Default Resources", "AddressableAssetsData", "TextMesh Pro", "XR",
        };

        public List<string> CodeExclude { get; private set; } = new List<string>
        {
            "Assets/_Packs/", "Assets/Plugins/", "Assets/TextMesh Pro/",
        };

        public string SceneRoot { get; private set; } = "Environment";

        public List<string> SceneLocationGroups { get; private set; } = new List<string>
        {
            "Lights/Realtime", "Lights/Baked", "Lights/Mixed", "Models", "Props", "Static/Models", "Static/Props",
        };

        public List<string> ScenePrefabExempt { get; private set; } = new List<string>
        {
            "Camera", "Light", "ReflectionProbe", "LightProbeGroup", "Volume", "EventSystem",
        };

        public List<string> AgentPointerFiles { get; private set; } = new List<string>
        {
            "CLAUDE.md", "GEMINI.md", "QWEN.md",
        };

        public bool AutoSync { get; private set; } = true;

        public int MaxReportLines { get; private set; } = 60;

        public static RulesConfig Load(string projectRoot)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));

            RulesConfig config = new RulesConfig();
            string path = Path.Combine(projectRoot, FolderName, FileName);

            if (File.Exists(path) == false)
                return config;

            foreach (string raw in File.ReadAllLines(path))
            {
                config.ApplyLine(raw);
            }

            return config;
        }

        public string ResolveRootNamespace(string projectRoot)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));

            if (RootNamespace.Length > 0)
                return RootNamespace;

            string folder = new DirectoryInfo(projectRoot).Name;
            string derived = NameStyle.ConvertToIdentifier(folder);
            return derived.Length > 0 ? derived : "Game";
        }

        public bool IsExcluded(string relativePath)
        {
            Guard.RequireNotNull(relativePath, nameof(relativePath));

            foreach (string fragment in CodeExclude)
            {
                if (relativePath.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static bool IsEnabled(string value, bool fallback)
        {
            if (value.Equals("true", StringComparison.OrdinalIgnoreCase))
                return true;

            if (value.Equals("false", StringComparison.OrdinalIgnoreCase))
                return false;

            return fallback;
        }

        private static int ParseInt(string value, int fallback)
        {
            bool parsed = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result);
            return parsed ? result : fallback;
        }

        private static List<string> ParseList(string value)
        {
            List<string> items = new List<string>();

            foreach (string part in value.Split(ListSeparators))
            {
                string item = part.Trim();

                if (item.Length > 0)
                    items.Add(item);
            }

            return items;
        }

        private void ApplyLine(string raw)
        {
            string line = raw.Trim();

            if (line.Length == 0 || line[0] == '#')
                return;

            int separator = line.IndexOf('=');

            if (separator <= 0)
                return;

            string key = line.Substring(0, separator).Trim().ToLowerInvariant();
            string value = line.Substring(separator + 1).Trim();
            Apply(key, value);
        }

        private void Apply(string key, string value)
        {
            switch (key)
            {
                case "root_namespace":
                    RootNamespace = value;
                    break;
                case "serialized_private_field_style":
                    SerializedPrivateFieldStyle = value;
                    break;
                case "max_if_nesting":
                    MaxIfNesting = ParseInt(value, MaxIfNesting);
                    break;
                case "require_namespace":
                    RequireNamespace = IsEnabled(value, RequireNamespace);
                    break;
                case "scripts_root":
                    ScriptsRoot = value.Replace('\\', '/').TrimEnd('/');
                    break;
                case "root_folders":
                    RootFolders = ParseList(value);
                    break;
                case "allowed_root_folders":
                    AllowedRootFolders = ParseList(value);
                    break;
                case "code_exclude":
                    CodeExclude = ParseList(value);
                    break;
                case "scene_root":
                    SceneRoot = value;
                    break;
                case "scene_location_groups":
                    SceneLocationGroups = ParseList(value);
                    break;
                case "scene_prefab_exempt":
                    ScenePrefabExempt = ParseList(value);
                    break;
                case "agent_pointer_files":
                    AgentPointerFiles = ParseList(value);
                    break;
                case "auto_sync":
                    AutoSync = IsEnabled(value, AutoSync);
                    break;
                case "max_report_lines":
                    MaxReportLines = ParseInt(value, MaxReportLines);
                    break;
            }
        }
    }
}
