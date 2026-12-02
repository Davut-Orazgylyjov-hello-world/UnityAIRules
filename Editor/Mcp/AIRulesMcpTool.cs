using DayZeroStudio.UnityAIRules.Core;
using DayZeroStudio.UnityAIRules.Editor;
using MCPForUnity.Editor.Helpers;
using MCPForUnity.Editor.Tools;
using Newtonsoft.Json.Linq;

namespace DayZeroStudio.UnityAIRules.Mcp
{
    [McpForUnityTool(
        "ai_rules",
        Description = "Mandatory studio rules for this Unity project plus tools that enforce them. " +
            "Call with Command='rules' once before you create or edit scripts, scenes, prefabs, materials or models, and follow what it returns. " +
            "Then use it instead of reading or grepping files: 'map' prints a compact project map, 'new <kind> <path>' creates a script from the studio template, " +
            "'fix' and 'check' auto-fix and report C# style in changed files, 'scene check|fix', 'scene scaffold <Location>', " +
            "'assets check|fix', 'structure', 'help'. Output is compact text.")]
    public static class AIRulesMcpTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Command line, for example: rules | check | fix | map --members Assets/_Scripts/UI | new mono Gameplay/PlayerHealth | scene check | assets fix | help")]
            public string Command { get; set; }
        }

        public static object HandleCommand(JObject @params)
        {
            if (@params == null)
                return new ErrorResponse("Parameter 'Command' is required.\n" + CoreCommands.Help);

            JToken token = @params["Command"] ?? @params["command"];
            string command = token != null ? token.ToString() : string.Empty;

            if (command.Trim().Length == 0)
                return new ErrorResponse("Parameter 'Command' is required.\n" + CoreCommands.Help);

            CommandResult result = EditorCommands.Run(command);
            return new SuccessResponse(result.Output, new { exitCode = result.ExitCode });
        }
    }
}
