using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands.Help;

/// <summary>
/// Opens the Magnetar Client Discord invite using "?discord".
/// </summary>
public sealed class DiscordHelpCommand : IConsoleCommand
{
    private const string Url = "https://discord.gg/mDeAWbfnKP";

    public char Prefix => '?';

    public CommandNode Build()
    {
        return CommandNode.Literal("discord")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("open Discord invite")
            .Executes(_ => HelpLinkOpener.Open(Url, "Discord"));
    }
}
