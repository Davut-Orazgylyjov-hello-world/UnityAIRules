using System;
using System.IO;
using DayZeroStudio.UnityAIRules.Core;
using UnityEditor;

namespace DayZeroStudio.UnityAIRules.Editor
{
    public static class AIRulesBatch
    {
        private const string ArgumentName = "-airules";

        public static void Run()
        {
            CommandResult result = EditorCommands.Run(ReadCommand());
            string reportFolder = Path.Combine(PackageLocator.ProjectRoot, "Library", "AIRules");
            Directory.CreateDirectory(reportFolder);
            File.WriteAllText(Path.Combine(reportFolder, "last-report.txt"), result.Output);
            Console.WriteLine(result.Output);
            EditorApplication.Exit(result.ExitCode);
        }

        private static string ReadCommand()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, ArgumentName);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : "check --all";
        }
    }
}
