using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class ProjectFiles
    {
        private const int GitTimeoutMilliseconds = 15000;

        public static string ConvertToRelative(string projectRoot, string path)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(path, nameof(path));

            string full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(projectRoot, path));
            string root = Path.GetFullPath(projectRoot).TrimEnd('\\', '/');
            bool isInside = full.Length > root.Length && full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && IsSeparator(full[root.Length]);
            string relative = isInside ? full.Substring(root.Length + 1) : full;
            return relative.Replace('\\', '/');
        }

        public static bool IsIgnoredByUnity(string relativePath)
        {
            Guard.RequireNotNull(relativePath, nameof(relativePath));

            return relativePath.Contains("~/") || relativePath.Contains("/.");
        }

        public static List<string> FindScripts(string projectRoot, string relativeFolder, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(relativeFolder, nameof(relativeFolder));
            Guard.RequireNotNull(config, nameof(config));

            List<string> result = new List<string>();
            string folder = Path.Combine(projectRoot, relativeFolder);

            if (Directory.Exists(folder) == false)
                return result;

            foreach (string file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                string relative = ConvertToRelative(projectRoot, file);

                if (IsIgnoredByUnity(relative) == false && config.IsExcluded(relative) == false)
                    result.Add(relative);
            }

            result.Sort(CompareByFolder);
            return result;
        }

        public static List<string> ResolveScripts(string projectRoot, List<string> paths, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(paths, nameof(paths));
            Guard.RequireNotNull(config, nameof(config));

            List<string> result = new List<string>();

            foreach (string path in paths)
            {
                string relative = ConvertToRelative(projectRoot, path);
                string full = Path.Combine(projectRoot, relative);

                if (Directory.Exists(full))
                {
                    result.AddRange(FindScripts(projectRoot, relative, config));
                    continue;
                }

                if (File.Exists(full) && relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    result.Add(relative);
            }

            return result;
        }

        public static List<string> FindChangedScripts(string projectRoot, string baseRef, RulesConfig config)
        {
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));
            Guard.RequireNotNull(baseRef, nameof(baseRef));
            Guard.RequireNotNull(config, nameof(config));

            HashSet<string> files = new HashSet<string>();
            string status = RunGit(projectRoot, "-c core.quotepath=false status --porcelain --untracked-files=all");

            if (status == null)
                return null;

            foreach (string line in status.Split('\n'))
            {
                AddStatusLine(files, line);
            }

            string diff = baseRef.Length > 0 ? RunGit(projectRoot, "-c core.quotepath=false diff --name-only --diff-filter=ACMR " + baseRef + "...HEAD") : string.Empty;

            foreach (string line in (diff ?? string.Empty).Split('\n'))
            {
                files.Add(line.Trim());
            }

            return FilterScripts(projectRoot, files, config);
        }

        private static bool IsSeparator(char c)
        {
            return c == '\\' || c == '/';
        }

        private static int CompareByFolder(string left, string right)
        {
            int byFolder = string.CompareOrdinal(Path.GetDirectoryName(left), Path.GetDirectoryName(right));
            return byFolder != 0 ? byFolder : string.CompareOrdinal(left, right);
        }

        private static List<string> FilterScripts(string projectRoot, HashSet<string> files, RulesConfig config)
        {
            string gitRoot = (RunGit(projectRoot, "rev-parse --show-toplevel") ?? projectRoot).Trim();
            List<string> result = new List<string>();

            foreach (string file in files)
            {
                if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) == false)
                    continue;

                string relative = ConvertToRelative(projectRoot, Path.Combine(gitRoot, file));
                bool isChecked = relative.StartsWith("Assets/", StringComparison.Ordinal) && IsIgnoredByUnity(relative) == false && config.IsExcluded(relative) == false;

                if (isChecked && File.Exists(Path.Combine(projectRoot, relative)))
                    result.Add(relative);
            }

            result.Sort(CompareByFolder);
            return result;
        }

        private static void AddStatusLine(HashSet<string> files, string line)
        {
            if (line.Length < 4 || line[0] == 'D' || line[1] == 'D')
                return;

            string path = line.Substring(3).Trim();
            int rename = path.IndexOf(" -> ", StringComparison.Ordinal);

            if (rename >= 0)
                path = path.Substring(rename + 4);

            files.Add(path.Trim('"'));
        }

        private static string RunGit(string workingDirectory, string arguments)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                using (Process process = Process.Start(info))
                {
                    if (process == null)
                        return null;

                    process.BeginErrorReadLine();
                    string output = process.StandardOutput.ReadToEnd();
                    bool hasExited = process.WaitForExit(GitTimeoutMilliseconds);
                    return hasExited && process.ExitCode == 0 ? output : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
