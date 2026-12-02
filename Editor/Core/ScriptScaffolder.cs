using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class ScriptScaffolder
    {
        private const string Kinds = "mono, class, static, so, interface, enum";

        public static CommandResult Create(string projectRoot, RulesConfig config, string kind, string path)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(config, nameof(config));
            Guard.RequireNotNull(kind, nameof(kind));
            Guard.RequireNotNull(path, nameof(path));

            string relative = Normalize(config, path);
            bool isUnsafe = relative.Contains("..") || relative.Contains(":");

            if (isUnsafe)
                return new CommandResult(2, "Path must stay inside the project: " + path);

            string name = Path.GetFileNameWithoutExtension(relative);
            string absolute = Path.Combine(projectRoot, relative);

            if (NameStyle.IsPascal(name) == false)
                return new CommandResult(2, "Script name '" + name + "' must be PascalCase");

            if (kind == "interface" && NameStyle.IsInterfaceName(name) == false)
                return new CommandResult(2, "Interface name '" + name + "' must start with 'I'");

            if (File.Exists(absolute))
                return new CommandResult(2, "File already exists: " + relative);

            string namespaceName = BuildNamespace(projectRoot, config, relative);
            string body = BuildBody(kind, name, namespaceName);

            if (body == null)
                return new CommandResult(2, "Unknown kind '" + kind + "'. Kinds: " + Kinds);

            string folder = Path.GetDirectoryName(absolute);

            if (string.IsNullOrEmpty(folder) == false)
                Directory.CreateDirectory(folder);

            File.WriteAllText(absolute, body.Replace("\n", Environment.NewLine), new UTF8Encoding(false));
            return new CommandResult(0, "Created " + relative + " (" + kind + " " + namespaceName + "." + name + ")");
        }

        private static string Normalize(RulesConfig config, string path)
        {
            string relative = path.Replace('\\', '/').TrimStart('/');

            if (relative.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) == false)
                relative = config.ScriptsRoot + "/" + relative;

            if (relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) == false)
                relative += ".cs";

            return relative;
        }

        private static string BuildNamespace(string projectRoot, RulesConfig config, string relative)
        {
            string scriptsRoot = config.ScriptsRoot + "/";
            bool isUnderScripts = relative.StartsWith(scriptsRoot, StringComparison.OrdinalIgnoreCase);
            string tail = isUnderScripts ? relative.Substring(scriptsRoot.Length) : relative.Substring("Assets/".Length);
            List<string> segments = new List<string> { config.ResolveRootNamespace(projectRoot) };
            string[] folders = tail.Split('/');

            for (int i = 0; i < folders.Length - 1; i++)
            {
                string segment = NameStyle.ConvertToIdentifier(folders[i]);

                if (segment.Length > 0 && segment != "Scripts")
                    segments.Add(segment);
            }

            return string.Join(".", segments);
        }

        private static string BuildBody(string kind, string name, string namespaceName)
        {
            switch (kind)
            {
                case "mono":
                    return Wrap(namespaceName, "using UnityEngine;", "public class " + name + " : MonoBehaviour");
                case "class":
                    return Wrap(namespaceName, string.Empty, "public class " + name);
                case "static":
                    return Wrap(namespaceName, string.Empty, "public static class " + name);
                case "so":
                    string menu = "[CreateAssetMenu(fileName = \"" + name + "\", menuName = \"" + namespaceName.Replace('.', '/') + "/" + name + "\")]";
                    return Wrap(namespaceName, "using UnityEngine;", menu + "\n    public class " + name + " : ScriptableObject");
                case "interface":
                    return Wrap(namespaceName, string.Empty, "public interface " + name);
                case "enum":
                    return Wrap(namespaceName, string.Empty, "public enum " + name);
                default:
                    return null;
            }
        }

        private static string Wrap(string namespaceName, string usings, string declaration)
        {
            StringBuilder builder = new StringBuilder();

            if (usings.Length > 0)
                builder.Append(usings).Append("\n\n");

            builder.Append("namespace ").Append(namespaceName).Append("\n{\n");
            builder.Append("    ").Append(declaration).Append("\n    {\n    }\n}\n");
            return builder.ToString();
        }
    }
}
