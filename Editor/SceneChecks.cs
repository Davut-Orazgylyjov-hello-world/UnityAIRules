using System;
using System.Collections.Generic;
using System.Text;
using DayZeroStudio.UnityAIRules.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DayZeroStudio.UnityAIRules.Editor
{
    internal sealed class SceneChecks
    {
        private const string StaticGroup = "Static";
        private const StaticEditorFlags RequiredFlags =
            StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.BatchingStatic |
            StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        private static readonly string[] LightModes = { "Realtime", "Baked", "Mixed" };

        private readonly RulesConfig _config;
        private readonly bool _isFixing;
        private readonly List<string> _lines = new List<string>();
        private readonly StaticEditorFlags _allFlags;
        private int _errors;
        private int _fixed;

        private SceneChecks(RulesConfig config, bool isFixing)
        {
            _config = config;
            _isFixing = isFixing;

            foreach (StaticEditorFlags flag in Enum.GetValues(typeof(StaticEditorFlags)))
            {
                _allFlags |= flag;
            }
        }

        public static CommandResult Run(bool isFixing)
        {
            SceneChecks checks = new SceneChecks(RulesConfig.Load(PackageLocator.ProjectRoot), isFixing);
            int scenes = 0;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (scene.isLoaded == false)
                    continue;

                checks.CheckScene(scene);
                scenes++;
            }

            return checks.BuildResult(scenes);
        }

        public static CommandResult Scaffold(string location)
        {
            Guard.RequireNotNull(location, nameof(location));

            if (location.Length == 0)
                return new CommandResult(2, "Usage: scene scaffold <Location>");

            RulesConfig config = RulesConfig.Load(PackageLocator.ProjectRoot);
            SceneChecks checks = new SceneChecks(config, true);
            Scene scene = SceneManager.GetActiveScene();

            if (scene.IsValid() == false)
                return new CommandResult(2, "No active scene to scaffold");

            Transform root = checks.FindOrCreate(scene, null, config.SceneRoot);
            Transform parent = checks.FindOrCreate(scene, root, location);

            foreach (string group in config.SceneLocationGroups)
            {
                checks.CreateGroup(scene, parent, group);
            }

            if (checks._fixed == 0)
                return new CommandResult(0, "OK (" + GetPath(parent) + " already has all groups)");

            EditorSceneManager.MarkSceneDirty(scene);
            return new CommandResult(0, "Created " + checks._fixed + " objects under " + GetPath(parent) + " in scene '" + scene.name + "' (not saved)");
        }

        private static string GetPath(Transform transform)
        {
            StringBuilder builder = new StringBuilder(transform.name);
            Transform current = transform.parent;

            while (current != null)
            {
                builder.Insert(0, current.name + "/");
                current = current.parent;
            }

            return builder.ToString();
        }

        private static Transform FindGroup(Transform location, string path)
        {
            Transform group = location.Find(path);
            return group != null ? group : location.Find(path.Replace("Baked", "Backed"));
        }

        private static bool HasDynamicComponent(GameObject target)
        {
            return target.GetComponent("Animator") != null || target.GetComponent("Animation") != null || target.GetComponent("Rigidbody") != null;
        }

        private CommandResult BuildResult(int scenes)
        {
            if (_lines.Count == 0 && _fixed == 0)
                return new CommandResult(0, "OK (" + scenes + " open scenes checked)");

            StringBuilder builder = new StringBuilder();
            int limit = _config.MaxReportLines > 0 ? _config.MaxReportLines : int.MaxValue;

            for (int i = 0; i < _lines.Count && i < limit; i++)
            {
                builder.AppendLine(_lines[i]);
            }

            if (_lines.Count > limit)
                builder.Append("... +").Append(_lines.Count - limit).AppendLine(" more");

            if (_fixed > 0)
                builder.Append("Fixed Static flags on ").Append(_fixed).AppendLine(" objects (scene not saved).");

            builder.Append(_errors).Append(" errors, ").Append(_lines.Count - _errors).Append(" warnings in ").Append(scenes).Append(" scenes.");
            return new CommandResult(_errors > 0 ? 1 : 0, builder.ToString());
        }

        private void CheckScene(Scene scene)
        {
            Transform root = null;

            foreach (GameObject target in scene.GetRootGameObjects())
            {
                if (target.name == _config.SceneRoot)
                    root = target.transform;

                Visit(target, false, false);
            }

            if (root == null)
            {
                AddWarning("P004", scene.name + ": no root object '" + _config.SceneRoot + "' (run 'scene scaffold <Location>')");
                return;
            }

            foreach (Transform location in root)
            {
                CheckLocation(location);
            }
        }

        private void Visit(GameObject target, bool isUnderStatic, bool isPrefabReported)
        {
            bool isStatic = isUnderStatic || target.name == StaticGroup;
            bool isReported = isPrefabReported || IsLoosePrefabCandidate(target);
            CheckStatic(target, isStatic);

            if (isReported && isPrefabReported == false)
                AddError("P001", GetPath(target.transform) + " is not a prefab or prefab variant instance");

            foreach (Transform child in target.transform)
            {
                Visit(child.gameObject, isStatic, isReported);
            }
        }

        private bool IsLoosePrefabCandidate(GameObject target)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(target))
                return false;

            Component[] components = target.GetComponents<Component>();

            if (components.Length <= 1)
                return false;

            foreach (Component component in components)
            {
                if (component != null && _config.ScenePrefabExempt.Contains(component.GetType().Name))
                    return false;
            }

            return true;
        }

        private void CheckStatic(GameObject target, bool isUnderStatic)
        {
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(target);
            bool isFull = (flags & RequiredFlags) == RequiredFlags;
            bool isWrong = isFull == false && (flags != 0 || isUnderStatic);

            if (isWrong && _isFixing)
            {
                Undo.RecordObject(target, "AI Rules: Static flags");
                GameObjectUtility.SetStaticEditorFlags(target, _allFlags);
                EditorSceneManager.MarkSceneDirty(target.scene);
                _fixed++;
                return;
            }

            if (isWrong)
            {
                AddError("P002", GetPath(target.transform) + ": Static must have all flags on (Everything)");
                return;
            }

            if (flags != 0 && HasDynamicComponent(target))
                AddWarning("P003", GetPath(target.transform) + " is Static but has Animator/Animation/Rigidbody");
        }

        private void CheckLocation(Transform location)
        {
            foreach (string group in _config.SceneLocationGroups)
            {
                if (FindGroup(location, group) == null)
                    AddWarning("P004", GetPath(location) + ": missing group '" + group + "'");
            }

            foreach (string mode in LightModes)
            {
                Transform group = FindGroup(location, "Lights/" + mode);

                if (group != null)
                    CheckLights(group, mode);
            }
        }

        private void CheckLights(Transform group, string mode)
        {
            foreach (Light light in group.GetComponentsInChildren<Light>(true))
            {
                string actual = light.lightmapBakeType.ToString();

                if (actual != mode)
                    AddWarning("P005", GetPath(light.transform) + ": light mode is " + actual + " but it is under Lights/" + mode);
            }
        }

        private Transform FindOrCreate(Scene scene, Transform parent, string name)
        {
            Transform existing = parent != null ? parent.Find(name) : FindRoot(scene, name);

            if (existing != null)
                return existing;

            GameObject created = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(created, "AI Rules: scene group");
            SceneManager.MoveGameObjectToScene(created, scene);

            if (parent != null)
                created.transform.SetParent(parent, false);

            _fixed++;
            return created.transform;
        }

        private Transform FindRoot(Scene scene, string name)
        {
            foreach (GameObject target in scene.GetRootGameObjects())
            {
                if (target.name == name)
                    return target.transform;
            }

            return null;
        }

        private void CreateGroup(Scene scene, Transform location, string path)
        {
            Transform current = location;
            bool isStatic = false;

            foreach (string name in path.Split('/'))
            {
                int before = _fixed;
                current = FindOrCreate(scene, current, name);
                isStatic = isStatic || name == StaticGroup;
                bool isCreated = _fixed > before;

                if (isStatic && isCreated)
                    GameObjectUtility.SetStaticEditorFlags(current.gameObject, _allFlags);
            }
        }

        private void AddError(string rule, string message)
        {
            _errors++;
            _lines.Add("E " + rule + " " + message);
        }

        private void AddWarning(string rule, string message)
        {
            _lines.Add("W " + rule + " " + message);
        }
    }
}
