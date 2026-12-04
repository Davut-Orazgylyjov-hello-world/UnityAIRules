using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class CoreCommands
    {
        public const string Help =
            "Commands:\n" +
            "  rules [topic]                                                    print the mandatory project rules (topics: code-style, architecture, unity-assets, project-structure, tools)\n" +
            "  check [paths] [--all] [--base <git-ref>] [--no-warn] [--max N]   C# style report (default: files changed in git)\n" +
            "  fix [paths] [--all]                                              auto-fix blank lines and one-line bodies, then report the rest\n" +
            "  new <mono|class|static|so|interface|enum> <path>                 create a script from the studio template\n" +
            "  map [folder] [--members]                                         compact project map\n" +
            "  structure                                                        check Assets root folders\n" +
            "  init-structure                                                   create the standard Assets/_Folders\n" +
            "Unity only (MCP tool ai_rules, menu Tools/AI Rules, or batch mode):\n" +
            "  scene check|fix | scene scaffold <Location> | assets check|fix [folder] | sync";

        private static readonly Regex RefRegex = new Regex(@"^[\w./~^@{}-]+$", RegexOptions.Compiled);

        private sealed class Options
        {
            public List<string> Paths { get; } = new List<string>();

            public bool IsAll { get; set; }

            public bool HasMembers { get; set; }

            public bool HasWarnings { get; set; } = true;

            public string BaseRef { get; set; } = string.Empty;

            public int MaxLines { get; set; } = -1;
        }

        public static CommandResult Run(IList<string> arguments, string projectRoot)
        {
            Guard.RequireNotNull(arguments, nameof(arguments));
            Guard.RequireNotNull(projectRoot, nameof(projectRoot));

            if (arguments.Count == 0)
                return new CommandResult(2, Help);

            RulesConfig config = RulesConfig.Load(projectRoot);
            Options options = ParseOptions(arguments);

            switch (arguments[0])
            {
                case "rules":
                    return RulesReader.Read(projectRoot, options.Paths.Count > 0 ? options.Paths[0] : string.Empty);
                case "check":
                    return Check(projectRoot, config, options, false);
                case "fix":
                    return Check(projectRoot, config, options, true);
                case "new":
                    return Create(projectRoot, config, options);
                case "map":
                    return ProjectMap.Build(projectRoot, config, options.Paths.Count > 0 ? options.Paths[0] : string.Empty, options.HasMembers);
                case "structure":
                    return StructureChecker.Check(projectRoot, config);
                case "init-structure":
                    return StructureChecker.CreateFolders(projectRoot, config);
                case "help":
                    return new CommandResult(0, Help);
                case "scene":
                case "assets":
                case "sync":
                    return new CommandResult(2, "'" + arguments[0] + "' needs the Unity Editor: call it through the ai_rules MCP tool, the Tools/AI Rules menu or batch mode");
                default:
                    return new CommandResult(2, "Unknown command '" + arguments[0] + "'.\n" + Help);
            }
        }

        private static Options ParseOptions(IList<string> arguments)
        {
            Options options = new Options();

            for (int i = 1; i < arguments.Count; i++)
            {
                string argument = arguments[i];
                string next = i + 1 < arguments.Count ? arguments[i + 1] : string.Empty;

                switch (argument)
                {
                    case "--all":
                        options.IsAll = true;
                        break;
                    case "--members":
                        options.HasMembers = true;
                        break;
                    case "--no-warn":
                        options.HasWarnings = false;
                        break;
                    case "--base":
                        options.BaseRef = next;
                        i++;
                        break;
                    case "--max":
                        options.MaxLines = ParseMax(next);
                        i++;
                        break;
                    default:
                        options.Paths.Add(argument);
                        break;
                }
            }

            return options;
        }

        private static int ParseMax(string value)
        {
            bool isParsed = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result);
            return isParsed ? result : -1;
        }

        private static CommandResult Create(string projectRoot, RulesConfig config, Options options)
        {
            if (options.Paths.Count < 2)
                return new CommandResult(2, "Usage: new <mono|class|static|so|interface|enum> <path>");

            return ScriptScaffolder.Create(projectRoot, config, options.Paths[0], options.Paths[1]);
        }

        private static string FindProblem(string projectRoot, Options options)
        {
            bool isBadRef = options.BaseRef.Length > 0 && (options.BaseRef[0] == '-' || RefRegex.IsMatch(options.BaseRef) == false);

            if (isBadRef)
                return "Invalid git ref for --base: " + options.BaseRef;

            foreach (string path in options.Paths)
            {
                string full = Path.Combine(projectRoot, ProjectFiles.ConvertToRelative(projectRoot, path));

                if (File.Exists(full) == false && Directory.Exists(full) == false)
                    return "Path not found: " + path;
            }

            return null;
        }

        private static List<string> SelectScripts(string projectRoot, RulesConfig config, Options options)
        {
            if (options.Paths.Count > 0)
                return ProjectFiles.ResolveScripts(projectRoot, options.Paths, config);

            if (options.IsAll)
                return ProjectFiles.FindScripts(projectRoot, "Assets", config);

            return ProjectFiles.FindChangedScripts(projectRoot, options.BaseRef, config);
        }

        private static CommandResult Check(string projectRoot, RulesConfig config, Options options, bool isFixing)
        {
            string problem = FindProblem(projectRoot, options);

            if (problem != null)
                return new CommandResult(2, problem);

            List<string> scripts = SelectScripts(projectRoot, config, options);

            if (scripts == null)
                return new CommandResult(2, "No git repository here (or git is not installed): pass file or folder paths, or use --all");

            if (scripts.Count == 0)
                return new CommandResult(0, "OK (no C# files to check)");

            List<Violation> violations = new List<Violation>();
            ProjectIndex index = ProjectIndex.Build(projectRoot, config);
            int fixedCount = 0;

            foreach (string script in scripts)
            {
                if (isFixing)
                    fixedCount += CodeStyleChecker.FixFile(projectRoot, script, config);

                violations.AddRange(CodeStyleChecker.CheckFile(projectRoot, script, config, index));
            }

            int maxLines = options.MaxLines >= 0 ? options.MaxLines : config.MaxReportLines;
            string report = ReportFormatter.Format(violations, scripts.Count, maxLines, options.HasWarnings);
            string prefix = isFixing ? "Fixed " + fixedCount + " issues.\n" : string.Empty;
            bool hasErrors = violations.Exists(violation => violation.Severity == Severity.Error);
            return new CommandResult(hasErrors ? 1 : 0, prefix + report);
        }
    }
}
