using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Compilation;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace DayZeroStudio.UnityAIRules.Editor
{
    internal static class PackageLocator
    {
        private const string AssemblyDefinitionName = "DayZeroStudio.UnityAIRules.Editor";

        private static readonly Regex VersionRegex = new Regex("\"version\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);

        private static string CachedRoot;

        public static string ProjectRoot
        {
            get
            {
                DirectoryInfo parent = Directory.GetParent(Application.dataPath);

                if (parent == null)
                    throw new InvalidOperationException("Project root not found above " + Application.dataPath);

                return parent.FullName;
            }
        }

        public static string PackageRoot
        {
            get
            {
                if (CachedRoot == null)
                    CachedRoot = FindPackageRoot();

                return CachedRoot;
            }
        }

        public static string Version
        {
            get
            {
                string manifest = Path.Combine(PackageRoot ?? string.Empty, "package.json");

                if (File.Exists(manifest) == false)
                    return "0.0.0";

                Match match = VersionRegex.Match(File.ReadAllText(manifest));
                return match.Success ? match.Groups[1].Value : "0.0.0";
            }
        }

        private static string FindPackageRoot()
        {
            PackageInfo info = PackageInfo.FindForAssembly(typeof(PackageLocator).Assembly);

            if (info != null)
                return info.resolvedPath;

            string definition = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(AssemblyDefinitionName);

            if (string.IsNullOrEmpty(definition))
                return null;

            DirectoryInfo editorFolder = Directory.GetParent(Path.GetFullPath(definition));
            bool hasPackageFolder = editorFolder != null && editorFolder.Parent != null;
            return hasPackageFolder ? editorFolder.Parent.FullName : null;
        }
    }
}
