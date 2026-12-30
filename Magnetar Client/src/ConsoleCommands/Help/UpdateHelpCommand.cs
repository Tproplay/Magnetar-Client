using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands.Help;

/// <summary>
/// Opens the Magnetar Client GitHub releases page using "?update".
/// </summary>
public sealed class UpdateHelpCommand : IConsoleCommand
{
    private const string Url = "https://github.com/Tproplay/Magnetar-Client/releases";

    public char Prefix => '?';

    public CommandNode Build()
    {
        return CommandNode.Literal("update")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("open GitHub releases page")
            .Executes(_ => HelpLinkOpener.Open(Url, "releases"));
    }
}
