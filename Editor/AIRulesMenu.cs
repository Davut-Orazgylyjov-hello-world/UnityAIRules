using DayZeroStudio.UnityAIRules.Core;
using UnityEditor;
using UnityEngine;

namespace DayZeroStudio.UnityAIRules.Editor
{
    internal static class AIRulesMenu
    {
        private const string Root = "Tools/AI Rules/";

        [MenuItem(Root + "Check Changed Scripts", priority = 100)]
        private static void CheckChangedScripts()
        {
            Run("check");
        }

        [MenuItem(Root + "Check All Scripts", priority = 101)]
        private static void CheckAllScripts()
        {
            Run("check --all");
        }

        [MenuItem(Root + "Fix Changed Scripts", priority = 102)]
        private static void FixChangedScripts()
        {
            Run("fix");
        }

        [MenuItem(Root + "Fix All Scripts", priority = 103)]
        private static void FixAllScripts()
        {
            Run("fix --all");
        }

        [MenuItem(Root + "Check Project Structure", priority = 200)]
        private static void CheckStructure()
        {
            Run("structure");
        }

        [MenuItem(Root + "Create Standard Folders", priority = 201)]
        private static void CreateFolders()
        {
            Run("init-structure");
        }

        [MenuItem(Root + "Check Open Scenes", priority = 300)]
        private static void CheckScenes()
        {
            Run("scene check");
        }

        [MenuItem(Root + "Fix Open Scenes (Static flags)", priority = 301)]
        private static void FixScenes()
        {
            Run("scene fix");
        }

        [MenuItem(Root + "Check Assets (Materials, Models)", priority = 302)]
        private static void CheckAssets()
        {
            Run("assets check");
        }

        [MenuItem(Root + "Fix Assets (Materials, Models)", priority = 303)]
        private static void FixAssets()
        {
            Run("assets fix");
        }

        [MenuItem(Root + "Print Project Map", priority = 400)]
        private static void PrintMap()
        {
            Run("map");
        }

        [MenuItem(Root + "Sync Rules To Project", priority = 401)]
        private static void SyncRules()
        {
            Run("sync");
        }

        private static void Run(string command)
        {
            CommandResult result = EditorCommands.Run(command);
            string message = "[AI Rules] " + command + "\n" + result.Output;

            if (result.ExitCode == 0)
            {
                Debug.Log(message);
            }
            else
            {
                Debug.LogWarning(message);
            }
        }
    }
}
