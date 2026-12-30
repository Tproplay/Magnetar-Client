using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands.Help;

/// <summary>
/// Opens the Magnetar Client documentation page using "?doc".
/// </summary>
public sealed class DocHelpCommand : IConsoleCommand
{
    private const string Url = "https://github.com/Tproplay/Magnetar-Client/tree/master/docs";

    public char Prefix => '?';

    public CommandNode Build()
    {
        return CommandNode.Literal("doc")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("open documentation page")
            .Executes(_ => HelpLinkOpener.Open(Url, "docs"));
    }
}
