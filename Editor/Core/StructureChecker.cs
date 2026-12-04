using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class StructureChecker
    {
        private static readonly Dictionary<string, string> ExtensionFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".cs", "_Scripts" }, { ".unity", "_Scenes" }, { ".prefab", "_Prefabs" }, { ".mat", "_Materials" },
            { ".fbx", "_Meshes" }, { ".obj", "_Meshes" }, { ".blend", "_Meshes" }, { ".png", "_Textures or _Sprites" },
            { ".jpg", "_Textures or _Sprites" }, { ".tga", "_Textures" }, { ".psd", "_Textures or _Sprites" },
            { ".wav", "_Audio" }, { ".mp3", "_Audio" }, { ".ogg", "_Audio" }, { ".ttf", "_Fonts" }, { ".otf", "_Fonts" },
            { ".inputactions", "_Input" },
        };

        public static CommandResult Check(string projectRoot, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(config, nameof(config));

            string assets = Path.Combine(projectRoot, "Assets");

            if (Directory.Exists(assets) == false)
                return new CommandResult(2, "Assets folder not found in " + projectRoot);

            List<string> problems = new List<string>();
            CheckRootFolders(assets, config, problems);
            CheckRootFiles(assets, problems);
            CheckStrayScripts(projectRoot, assets, config, problems);

            if (problems.Count == 0)
                return new CommandResult(0, "OK (Assets structure follows the rules)");

            StringBuilder builder = new StringBuilder();

            foreach (string problem in problems)
            {
                builder.AppendLine(problem);
            }

            builder.Append(problems.Count).Append(" structure warnings.");
            return new CommandResult(0, builder.ToString());
        }

        public static CommandResult CreateFolders(string projectRoot, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(config, nameof(config));

            string assets = Path.Combine(projectRoot, "Assets");
            List<string> created = new List<string>();

            foreach (string folder in config.RootFolders)
            {
                string path = Path.Combine(assets, folder);

                if (Directory.Exists(path))
                    continue;

                Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path, ".gitkeep"), string.Empty);
                created.Add("Assets/" + folder);
            }

            string message = created.Count == 0 ? "OK (all standard folders exist)" : "Created: " + string.Join(", ", created);
            return new CommandResult(0, message);
        }

        private static bool IsListed(List<string> names, string name)
        {
            return names.Exists(item => item.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private static void CheckRootFolders(string assets, RulesConfig config, List<string> problems)
        {
            foreach (string directory in Directory.GetDirectories(assets))
            {
                string name = Path.GetFileName(directory);
                bool isAllowed = name.StartsWith("_", StringComparison.Ordinal) || name.StartsWith(".", StringComparison.Ordinal) || IsListed(config.AllowedRootFolders, name);

                if (isAllowed)
                    continue;

                problems.Add("W S001 Assets/" + name + "/ is not a standard root folder: own content -> Assets/_Folder, asset packs -> Assets/_Packs/, plugins -> Assets/Plugins/");
            }
        }

        private static void CheckRootFiles(string assets, List<string> problems)
        {
            foreach (string file in Directory.GetFiles(assets))
            {
                string name = Path.GetFileName(file);
                string extension = Path.GetExtension(name);

                if (extension == ".meta" || name.StartsWith(".", StringComparison.Ordinal))
                    continue;

                bool hasTarget = ExtensionFolders.TryGetValue(extension, out string target);
                string hint = hasTarget ? "Assets/" + target + "/" : "a matching Assets/_Folder";
                problems.Add("W S002 Assets/" + name + " is a loose file in Assets/: move to " + hint);
            }
        }

        private static void CheckStrayScripts(string projectRoot, string assets, RulesConfig config, List<string> problems)
        {
            string scriptsRoot = config.ScriptsRoot + "/";

            foreach (string directory in Directory.GetDirectories(assets, "_*"))
            {
                string relative = ProjectFiles.ConvertToRelative(projectRoot, directory) + "/";

                if (relative.Equals(scriptsRoot, StringComparison.OrdinalIgnoreCase) || config.IsExcluded(relative))
                    continue;

                AddStrayScripts(projectRoot, directory, config, problems);
            }
        }

        private static void AddStrayScripts(string projectRoot, string directory, RulesConfig config, List<string> problems)
        {
            string scriptsRoot = config.ScriptsRoot + "/";

            foreach (string file in Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories))
            {
                string relative = ProjectFiles.ConvertToRelative(projectRoot, file);
                bool isAllowed = relative.StartsWith(scriptsRoot, StringComparison.OrdinalIgnoreCase) || relative.Contains("/Editor/") || config.IsExcluded(relative);

                if (isAllowed)
                    continue;

                problems.Add("W S003 " + relative + " is a script outside " + config.ScriptsRoot + "/");
            }
        }
    }
}
