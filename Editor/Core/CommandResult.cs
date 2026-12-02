namespace DayZeroStudio.UnityAIRules.Core
{
    public sealed class CommandResult
    {
        public CommandResult(int exitCode, string output)
        {
            Guard.RequireNotNull(output, nameof(output));

            ExitCode = exitCode;
            Output = output.Replace("\r\n", "\n");
        }

        public int ExitCode { get; }

        public string Output { get; }
    }
}
