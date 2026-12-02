using System;
using System.Collections.Generic;
using System.IO;
using DayZeroStudio.UnityAIRules.Core;

namespace DayZeroStudio.UnityAIRules.Cli
{
    internal static class Program
    {
        private const string RootOption = "--root";

        private static int Main(string[] args)
        {
            List<string> arguments = new List<string>(args);
            string start = TakeRoot(arguments) ?? Directory.GetCurrentDirectory();
            string projectRoot = FindProjectRoot(start);

            if (projectRoot == null)
            {
                Console.Error.WriteLine("Unity project not found: no folder with Assets/ and ProjectSettings/ at or above " + start);
                return 2;
            }

            try
            {
                CommandResult result = CoreCommands.Run(arguments, projectRoot);
                Console.Out.WriteLine(result.Output);
                return result.ExitCode;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Internal error: " + exception.GetType().Name + ": " + exception.Message);
                return 2;
            }
        }

        private static string TakeRoot(List<string> arguments)
        {
            int index = arguments.IndexOf(RootOption);

            if (index < 0 || index + 1 >= arguments.Count)
                return null;

            string root = arguments[index + 1];
            arguments.RemoveRange(index, 2);
            return root;
        }

        private static string FindProjectRoot(string start)
        {
            DirectoryInfo current = new DirectoryInfo(Path.GetFullPath(start));

            while (current != null)
            {
                bool isProject = Directory.Exists(Path.Combine(current.FullName, "Assets")) && Directory.Exists(Path.Combine(current.FullName, "ProjectSettings"));

                if (isProject)
                    return current.FullName;

                current = current.Parent;
            }

            return null;
        }
    }
}
