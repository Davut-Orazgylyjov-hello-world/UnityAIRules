using System;
using System.Collections.Generic;
using System.Text;
using DayZeroStudio.UnityAIRules.Core;
using UnityEditor;
using UnityEngine;

namespace DayZeroStudio.UnityAIRules.Editor
{
    internal static class AssetChecks
    {
        private const int MaxListed = 30;

        public static CommandResult Run(bool isFixing, string folder)
        {
            Guard.RequireNotNull(folder, nameof(folder));

            string scope = folder.Length > 0 ? folder.Replace('\\', '/').TrimEnd('/') : "Assets";

            if (AssetDatabase.IsValidFolder(scope) == false)
                return new CommandResult(2, "Folder not found: " + scope);

            string[] folders = { scope };
            List<string> materials = FindMaterials(folders, out int materialCount);
            List<string> models = FindModels(folders, out int modelCount);

            if (materials.Count == 0 && models.Count == 0)
            {
                return new CommandResult(0, "OK (" + materialCount + " materials, " + modelCount + " models checked in " + scope + ")");
            }

            if (isFixing)
            {
                FixMaterials(materials);
                FixModels(models);
                return new CommandResult(0, "Fixed: GPU Instancing on " + materials.Count + " materials, Read/Write on " + models.Count + " models.");
            }

            StringBuilder builder = new StringBuilder();
            AppendGroup(builder, "E A001 materials without Enable GPU Instancing", materials);
            AppendGroup(builder, "E A002 models without Read/Write", models);
            builder.Append("Run 'assets fix' to fix all.");
            return new CommandResult(1, builder.ToString());
        }

        private static List<string> FindMaterials(string[] folders, out int total)
        {
            List<string> result = new List<string>();
            total = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:Material", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                if (path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) == false)
                    continue;

                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                total++;

                if (material != null && material.enableInstancing == false)
                    result.Add(path);
            }

            return result;
        }

        private static List<string> FindModels(string[] folders, out int total)
        {
            List<string> result = new List<string>();
            total = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:Model", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;

                if (importer == null)
                    continue;

                total++;

                if (importer.isReadable == false)
                    result.Add(path);
            }

            return result;
        }

        private static void FixMaterials(List<string> paths)
        {
            foreach (string path in paths)
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

                if (material == null)
                    continue;

                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }

            AssetDatabase.SaveAssets();
        }

        private static void FixModels(List<string> paths)
        {
            AssetDatabase.StartAssetEditing();

            try
            {
                foreach (string path in paths)
                {
                    ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;

                    if (importer == null)
                        continue;

                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static void AppendGroup(StringBuilder builder, string title, List<string> paths)
        {
            if (paths.Count == 0)
                return;

            builder.Append(title).Append(": ").Append(paths.Count).AppendLine();

            for (int i = 0; i < paths.Count && i < MaxListed; i++)
            {
                builder.Append("  ").AppendLine(paths[i]);
            }

            if (paths.Count > MaxListed)
                builder.Append("  ... +").Append(paths.Count - MaxListed).AppendLine(" more");
        }
    }
}
