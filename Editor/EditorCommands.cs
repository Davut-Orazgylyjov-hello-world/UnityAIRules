using System;
using System.Collections.Generic;
using System.Text;
using DayZeroStudio.UnityAIRules.Core;
using UnityEditor;

namespace DayZeroStudio.UnityAIRules.Editor
{
    public static class EditorCommands
    {
        public static CommandResult Run(string commandLine)
        {
            try
            {
                return Execute(Split(commandLine ?? string.Empty));
            }
            catch (Exception exception)
            {
                return new CommandResult(2, "Internal error: " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static CommandResult Execute(List<string> arguments)
        {
            if (arguments.Count == 0)
                return new CommandResult(2, CoreCommands.Help);

            string second = arguments.Count > 1 ? arguments[1] : string.Empty;
            string third = arguments.Count > 2 ? arguments[2] : string.Empty;

            switch (arguments[0])
            {
                case "sync":
                    return new CommandResult(0, RulesInstaller.Sync());
                case "assets":
                    return RunAssets(second, third);
                case "scene":
                    return RunScene(second, third);
                default:
                    return RunCore(arguments);
            }
        }

        private static CommandResult RunAssets(string action, string folder)
        {
            if (action != "check" && action != "fix")
                return new CommandResult(2, "Usage: assets check|fix [folder]");

            return AssetChecks.Run(action == "fix", folder);
        }

        private static CommandResult RunScene(string action, string argument)
        {
            switch (action)
            {
                case "check":
                    return SceneChecks.Run(false);
                case "fix":
                    return SceneChecks.Run(true);
                case "scaffold":
                    return SceneChecks.Scaffold(argument);
                default:
                    return new CommandResult(2, "Usage: scene check|fix | scene scaffold <Location>");
            }
        }

        private static CommandResult RunCore(List<string> arguments)
        {
            CommandResult result = CoreCommands.Run(arguments, PackageLocator.ProjectRoot);
            bool isWriting = arguments[0] == "fix" || arguments[0] == "new" || arguments[0] == "init-structure";

            if (isWriting)
                AssetDatabase.Refresh();

            return result;
        }

        private static List<string> Split(string commandLine)
        {
            List<string> arguments = new List<string>();
            StringBuilder current = new StringBuilder();
            bool isQuoted = false;

            foreach (char c in commandLine)
            {
                if (c == '"')
                {
                    isQuoted = isQuoted == false;
                    continue;
                }

                if (char.IsWhiteSpace(c) && isQuoted == false)
                {
                    Flush(arguments, current);
                    continue;
                }

                current.Append(c);
            }

            Flush(arguments, current);
            return arguments;
        }

        private static void Flush(List<string> arguments, StringBuilder current)
        {
            if (current.Length == 0)
                return;

            arguments.Add(current.ToString());
            current.Clear();
        }
    }
}
