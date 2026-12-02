using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class ProjectMap
    {
        private const int MaxTypesWithoutFolder = 150;
        private const int MaxMembersPerType = 12;

        private static readonly Regex DependencyRegex = new Regex("\"(com\\.[\\w.-]+)\"\\s*:", RegexOptions.Compiled);
        private static readonly Regex VersionRegex = new Regex(@"m_EditorVersion:\s*(\S+)", RegexOptions.Compiled);

        public static CommandResult Build(string projectRoot, RulesConfig config, string folder, bool includeMembers)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(config, nameof(config));
            Guard.RequireNotNull(folder, nameof(folder));

            string scope = folder.Length > 0 ? ProjectFiles.ConvertToRelative(projectRoot, folder) : "Assets";

            if (Directory.Exists(Path.Combine(projectRoot, scope)) == false)
                return new CommandResult(2, "Folder not found: " + scope);

            List<string> scripts = ProjectFiles.FindScripts(projectRoot, scope, config);
            StringBuilder builder = new StringBuilder();

            if (folder.Length == 0)
                AppendOverview(builder, projectRoot, config);

            bool isCollapsed = folder.Length == 0 && scripts.Count > MaxTypesWithoutFolder;

            if (isCollapsed)
            {
                AppendScriptCounts(builder, scripts);
            }
            else
            {
                AppendTypes(builder, projectRoot, scripts, includeMembers);
            }

            return new CommandResult(0, builder.ToString().TrimEnd());
        }

        private static string ReadText(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string GetFolder(string relativePath)
        {
            int slash = relativePath.LastIndexOf('/');
            return slash >= 0 ? relativePath.Substring(0, slash + 1) : string.Empty;
        }

        private static void AppendOverview(StringBuilder builder, string projectRoot, RulesConfig config)
        {
            Match version = VersionRegex.Match(ReadText(Path.Combine(projectRoot, "ProjectSettings", "ProjectVersion.txt")));
            builder.Append("Unity ").Append(version.Success ? version.Groups[1].Value : "?");
            builder.Append(" | root namespace: ").AppendLine(config.ResolveRootNamespace(projectRoot));
            AppendPackages(builder, projectRoot);
            AppendFolders(builder, projectRoot);
            AppendAssets(builder, projectRoot, "*.unity", "Scenes");
            AppendAssets(builder, projectRoot, "*.asmdef", "Asmdefs");
        }

        private static void AppendPackages(StringBuilder builder, string projectRoot)
        {
            List<string> packages = new List<string>();

            foreach (Match match in DependencyRegex.Matches(ReadText(Path.Combine(projectRoot, "Packages", "manifest.json"))))
            {
                string name = match.Groups[1].Value;

                if (name.StartsWith("com.unity.modules.", StringComparison.Ordinal) == false)
                    packages.Add(name);
            }

            builder.Append("Packages: ").AppendLine(string.Join(", ", packages));
        }

        private static void AppendFolders(StringBuilder builder, string projectRoot)
        {
            string assets = Path.Combine(projectRoot, "Assets");
            builder.AppendLine("Assets/ (files, without .meta):");

            foreach (string directory in Directory.GetDirectories(assets))
            {
                if (IsHidden(directory) == false)
                    AppendFolder(builder, directory);
            }
        }

        private static void AppendFolder(StringBuilder builder, string directory)
        {
            StringBuilder children = new StringBuilder();
            int total = CountOwnFiles(directory);

            foreach (string child in Directory.GetDirectories(directory))
            {
                if (IsHidden(child))
                    continue;

                int count = CountFiles(child);
                total += count;
                children.Append("    ").Append(Path.GetFileName(child)).Append("/ ").Append(count).AppendLine();
            }

            builder.Append("  ").Append(Path.GetFileName(directory)).Append("/ ").Append(total).AppendLine();
            builder.Append(children);
        }

        private static bool IsHidden(string directory)
        {
            string name = Path.GetFileName(directory);
            return name.StartsWith(".", StringComparison.Ordinal) || name.EndsWith("~", StringComparison.Ordinal);
        }

        private static int CountOwnFiles(string directory)
        {
            int count = 0;

            foreach (string file in Directory.GetFiles(directory))
            {
                string name = Path.GetFileName(file);
                bool isCounted = name.StartsWith(".", StringComparison.Ordinal) == false && name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) == false;

                if (isCounted)
                    count++;
            }

            return count;
        }

        private static int CountFiles(string directory)
        {
            int count = CountOwnFiles(directory);

            foreach (string child in Directory.GetDirectories(directory))
            {
                if (IsHidden(child) == false)
                    count += CountFiles(child);
            }

            return count;
        }

        private static void AppendAssets(StringBuilder builder, string projectRoot, string pattern, string title)
        {
            List<string> files = new List<string>();

            foreach (string file in Directory.GetFiles(Path.Combine(projectRoot, "Assets"), pattern, SearchOption.AllDirectories))
            {
                string relative = ProjectFiles.ConvertToRelative(projectRoot, file);

                if (ProjectFiles.IsIgnoredByUnity(relative) == false)
                    files.Add(relative);
            }

            if (files.Count == 0)
                return;

            builder.Append(title).AppendLine(":");

            foreach (string file in files)
            {
                builder.Append("  ").AppendLine(file);
            }
        }

        private static void AppendScriptCounts(StringBuilder builder, List<string> scripts)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();

            foreach (string script in scripts)
            {
                string folder = GetFolder(script);
                counts.TryGetValue(folder, out int count);
                counts[folder] = count + 1;
            }

            builder.Append("Scripts: ").Append(scripts.Count).AppendLine(" (too many to list; run 'map <folder>' for types)");

            foreach (KeyValuePair<string, int> pair in counts)
            {
                builder.Append("  ").Append(pair.Key).Append(' ').Append(pair.Value).AppendLine();
            }
        }

        private static void AppendTypes(StringBuilder builder, string projectRoot, List<string> scripts, bool includeMembers)
        {
            string currentHeader = null;
            builder.Append("Types (").Append(scripts.Count).AppendLine(" scripts), grouped as folder [namespace]:");

            foreach (string script in scripts)
            {
                FileModel model = CodeStyleChecker.ReadModel(script, File.ReadAllText(Path.Combine(projectRoot, script)));
                string namespaceName = model.Types.Count > 0 ? model.Types[0].Namespace : string.Empty;
                string header = GetFolder(script) + " [" + namespaceName + "]";

                if (header != currentHeader)
                {
                    currentHeader = header;
                    builder.AppendLine(header);
                }

                AppendScript(builder, Path.GetFileName(script), model, includeMembers);
            }
        }

        private static void AppendScript(StringBuilder builder, string fileName, FileModel model, bool includeMembers)
        {
            List<string> descriptions = new List<string>();

            foreach (TypeModel type in model.Types)
            {
                bool isHidden = type.Parent != null && type.Modifiers.Contains("public") == false;

                if (isHidden == false)
                    descriptions.Add(Describe(type, includeMembers));
            }

            string summary = descriptions.Count > 0 ? string.Join("; ", descriptions) : "(no types)";
            builder.Append("  ").Append(fileName).Append(": ").AppendLine(summary);
        }

        private static string Describe(TypeModel type, bool includeMembers)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(type.Kind).Append(' ');

            if (type.Parent != null)
                builder.Append(type.Parent.Name).Append('.');

            builder.Append(type.Name);

            if (type.Bases.Count > 0)
                builder.Append(" : ").Append(string.Join(", ", type.Bases));

            if (includeMembers == false)
                return builder.ToString();

            List<string> members = new List<string>();

            foreach (PropertyModel property in type.Properties)
            {
                if (property.IsPublic)
                    members.Add(property.TypeName + " " + property.Name);
            }

            foreach (MethodModel method in type.Methods)
            {
                if (method.IsPublic || type.IsInterface)
                    members.Add(DescribeMethod(method));
            }

            if (members.Count > MaxMembersPerType)
            {
                int hidden = members.Count - MaxMembersPerType;
                members = members.GetRange(0, MaxMembersPerType);
                members.Add("+" + hidden + " more");
            }

            if (members.Count > 0)
                builder.Append(" { ").Append(string.Join(", ", members)).Append(" }");

            return builder.ToString();
        }

        private static string DescribeMethod(MethodModel method)
        {
            List<string> parameters = new List<string>();

            foreach (ParameterModel parameter in method.Parameters)
            {
                parameters.Add(parameter.TypeName + " " + parameter.Name);
            }

            string prefix = method.ReturnType.Length > 0 ? method.ReturnType + " " : string.Empty;
            return prefix + method.Name + "(" + string.Join(", ", parameters) + ")";
        }
    }
}
