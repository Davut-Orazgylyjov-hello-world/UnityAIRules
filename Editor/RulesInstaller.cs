using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DayZeroStudio.UnityAIRules.Core;
using UnityEditor;
using UnityEngine;

namespace DayZeroStudio.UnityAIRules.Editor
{
    [InitializeOnLoad]
    internal static class RulesInstaller
    {
        private const string BeginMarker = RulesReader.BeginMarker;
        private const string EndMarker = RulesReader.EndMarker;
        private const string EditorConfigMarker = "# unity-ai-rules: managed";
        private const string AgentsFile = RulesReader.AgentsFile;
        private const string PointerBlock = "Follow the project rules in AGENTS.md strictly.\n@AGENTS.md";
        private const string ZenjectAttributeType = "Zenject.InjectOptionalAttribute";
        private const string ZenjectRule = "- Zenject: `[InjectOptional]` and `[Inject(Optional = true)]` are forbidden. They hide a missing binding, so a system silently stops working. Make every dependency required and add the missing binding; a scene without a real implementation gets an explicit null object bound in its installer. A default value on an injected parameter is optional injection too.";

        static RulesInstaller()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.update += SyncOnFirstUpdate;
        }

        private static string StampPath
        {
            get { return Path.Combine(PackageLocator.ProjectRoot, RulesConfig.FolderName, ".version"); }
        }

        public static string Sync()
        {
            string packageRoot = PackageLocator.PackageRoot;

            if (packageRoot == null)
                return "Package folder not found: nothing synced";

            string projectRoot = PackageLocator.ProjectRoot;
            string rulesFolder = Path.Combine(projectRoot, RulesConfig.FolderName);
            List<string> changed = new List<string>();
            Directory.CreateDirectory(rulesFolder);
            CopyConfig(packageRoot, rulesFolder, changed);
            RulesConfig config = RulesConfig.Load(projectRoot);
            CopyDocs(packageRoot, rulesFolder, config, changed);
            SyncEditorConfig(packageRoot, projectRoot, changed);
            SyncAgentFiles(packageRoot, projectRoot, config, changed);
            SyncCli(packageRoot, rulesFolder, changed);
            File.WriteAllText(StampPath, ComputeStamp(packageRoot));
            string summary = changed.Count == 0 ? "up to date" : "updated " + string.Join(", ", changed);
            return "Rules v" + PackageLocator.Version + " synced to project root: " + summary;
        }

        private static void SyncOnFirstUpdate()
        {
            EditorApplication.update -= SyncOnFirstUpdate;
            SyncIfNeeded();
        }

        private static void SyncIfNeeded()
        {
            string packageRoot = PackageLocator.PackageRoot;

            if (packageRoot == null)
            {
                Debug.LogWarning("[AI Rules] Package folder not found: rules were not synced. Run Tools/AI Rules/Sync Rules To Project.");
                return;
            }

            try
            {
                SyncWhenOutdated(packageRoot);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("[AI Rules] Sync failed: " + exception.Message);
            }
        }

        private static void SyncWhenOutdated(string packageRoot)
        {
            if (RulesConfig.Load(PackageLocator.ProjectRoot).AutoSync == false)
                return;

            bool isCurrent = File.Exists(StampPath) && File.ReadAllText(StampPath) == ComputeStamp(packageRoot);

            if (isCurrent)
                return;

            Debug.Log("[AI Rules] " + Sync());
        }

        private static string Normalize(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string ReadNormalized(string path)
        {
            return File.Exists(path) ? Normalize(File.ReadAllText(path)) : string.Empty;
        }

        private static void WriteIfChanged(string path, string content, string label, List<string> changed)
        {
            string normalized = Normalize(content);

            if (File.Exists(path) && ReadNormalized(path) == normalized)
                return;

            string folder = Path.GetDirectoryName(path);

            if (string.IsNullOrEmpty(folder) == false)
                Directory.CreateDirectory(folder);

            File.WriteAllText(path, normalized, new UTF8Encoding(false));
            changed.Add(label);
        }

        private static void CopyConfig(string packageRoot, string rulesFolder, List<string> changed)
        {
            string target = Path.Combine(rulesFolder, RulesConfig.FileName);

            if (File.Exists(target))
                return;

            string template = File.ReadAllText(Path.Combine(packageRoot, "Rules~", RulesConfig.FileName));
            WriteIfChanged(target, template, RulesConfig.FolderName + "/" + RulesConfig.FileName, changed);
        }

        private static bool HasZenject()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetType(ZenjectAttributeType, false) != null)
                    return true;
            }

            return false;
        }

        private static string FillTemplate(string template, RulesConfig config)
        {
            bool isUnderscore = config.SerializedPrivateFieldStyle == "_camelCase";
            return Normalize(template)
                .Replace("{{VERSION}}", PackageLocator.Version)
                .Replace("{{ZENJECT_RULE}}\n", HasZenject() ? ZenjectRule + "\n" : string.Empty)
                .Replace("{{SERIALIZED_STYLE}}", isUnderscore ? "_camelCase" : "camelCase")
                .Replace("{{SERIALIZED_EXAMPLE}}", isUnderscore ? "_speed" : "speed");
        }

        private static void CopyDocs(string packageRoot, string rulesFolder, RulesConfig config, List<string> changed)
        {
            int before = changed.Count;

            foreach (string file in Directory.GetFiles(Path.Combine(packageRoot, "Rules~", "docs"), "*.md"))
            {
                string text = FillTemplate(File.ReadAllText(file), config);
                WriteIfChanged(Path.Combine(rulesFolder, Path.GetFileName(file)), text, "doc", changed);
            }

            CollapseLabels(changed, before, RulesConfig.FolderName + "/*.md");
        }

        private static void CollapseLabels(List<string> changed, int from, string label)
        {
            if (changed.Count == from)
                return;

            changed.RemoveRange(from, changed.Count - from);
            changed.Add(label);
        }

        private static void SyncEditorConfig(string packageRoot, string projectRoot, List<string> changed)
        {
            string target = Path.Combine(projectRoot, ".editorconfig");
            bool isForeign = File.Exists(target) && ReadNormalized(target).StartsWith(EditorConfigMarker, StringComparison.Ordinal) == false;

            if (isForeign)
                return;

            string template = File.ReadAllText(Path.Combine(packageRoot, "Rules~", "editorconfig.template"));
            WriteIfChanged(target, template, ".editorconfig", changed);
        }

        private static void SyncAgentFiles(string packageRoot, string projectRoot, RulesConfig config, List<string> changed)
        {
            string core = FillTemplate(File.ReadAllText(Path.Combine(packageRoot, "Rules~", "AGENTS.core.md")), config);
            UpsertBlock(Path.Combine(projectRoot, AgentsFile), core, AgentsFile, changed);

            foreach (string pointer in config.AgentPointerFiles)
            {
                UpsertBlock(Path.Combine(projectRoot, pointer), PointerBlock, pointer, changed);
            }
        }

        private static void UpsertBlock(string path, string block, string label, List<string> changed)
        {
            string blockText = BeginMarker + "\n" + Normalize(block).Trim() + "\n" + EndMarker;
            string existing = ReadNormalized(path);
            int begin = existing.IndexOf(BeginMarker, StringComparison.Ordinal);
            int end = existing.IndexOf(EndMarker, StringComparison.Ordinal);
            string result;

            if (begin >= 0 && end > begin)
            {
                result = existing.Substring(0, begin) + blockText + existing.Substring(end + EndMarker.Length);
            }
            else
            {
                result = existing.Trim().Length == 0 ? blockText + "\n" : blockText + "\n\n" + existing;
            }

            WriteIfChanged(path, result, label, changed);
        }

        private static void SyncCli(string packageRoot, string rulesFolder, List<string> changed)
        {
            string target = Path.Combine(rulesFolder, "cli");
            string coreTarget = Path.Combine(target, "Core");
            string coreSource = Path.Combine(packageRoot, "Editor", "Core");
            int before = changed.Count;

            foreach (string file in Directory.GetFiles(Path.Combine(packageRoot, "Cli~")))
            {
                WriteIfChanged(Path.Combine(target, Path.GetFileName(file)), File.ReadAllText(file), "cli", changed);
            }

            foreach (string file in Directory.GetFiles(coreSource, "*.cs"))
            {
                WriteIfChanged(Path.Combine(coreTarget, Path.GetFileName(file)), File.ReadAllText(file), "cli", changed);
            }

            WriteIfChanged(Path.Combine(target, ".gitignore"), "bin/\nobj/\n", "cli", changed);

            foreach (string file in Directory.GetFiles(coreTarget, "*.cs"))
            {
                if (File.Exists(Path.Combine(coreSource, Path.GetFileName(file))))
                    continue;

                File.Delete(file);
                changed.Add("cli");
            }

            CollapseLabels(changed, before, RulesConfig.FolderName + "/cli");
        }

        private static string ComputeStamp(string packageRoot)
        {
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(Path.Combine(packageRoot, "Rules~"), "*", SearchOption.AllDirectories));
            files.AddRange(Directory.GetFiles(Path.Combine(packageRoot, "Cli~")));
            files.AddRange(Directory.GetFiles(Path.Combine(packageRoot, "Editor", "Core"), "*.cs"));
            files.Sort(string.CompareOrdinal);
            string config = Path.Combine(PackageLocator.ProjectRoot, RulesConfig.FolderName, RulesConfig.FileName);

            if (File.Exists(config))
                files.Add(config);

            using (MD5 md5 = MD5.Create())
            {
                foreach (string file in files)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(ReadNormalized(file));
                    md5.TransformBlock(bytes, 0, bytes.Length, null, 0);
                }

                md5.TransformFinalBlock(new byte[0], 0, 0);
                string hash = BitConverter.ToString(md5.Hash).Replace("-", string.Empty);
                string features = HasZenject() ? " zenject" : string.Empty;
                return PackageLocator.Version + " " + hash + features;
            }
        }
    }
}
