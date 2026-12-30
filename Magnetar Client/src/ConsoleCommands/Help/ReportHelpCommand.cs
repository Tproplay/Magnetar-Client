using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands.Help;

/// <summary>
/// Opens the Magnetar Client GitHub issues page using "?report".
/// </summary>
public sealed class ReportHelpCommand : IConsoleCommand
{
    private const string Url = "https://github.com/Tproplay/Magnetar-Client/issues";

    public char Prefix => '?';

    public CommandNode Build()
    {
        return CommandNode.Literal("report")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("open GitHub issues page")
            .Executes(_ => HelpLinkOpener.Open(Url, "issues"));
    }
}
