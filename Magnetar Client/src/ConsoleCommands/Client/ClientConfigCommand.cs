using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands.Client;

/// <summary>
/// Configures persistent client preferences via ".client-config".
/// Format: .client-config showhiddenmodules [on|off] (omit to toggle)
/// </summary>
public sealed class ClientConfigCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("client-config")
            .Describe("configure client preferences")
            .Then(CommandNode.Literal("showhiddenmodules")
                .Describe("toggle or set Hidden category visibility")
                .Executes(_ => SetShowHiddenModules(!ClientConfig.ShowHiddenModules))
                .Then(CommandNode.Literal("on")
                    .Describe("show Hidden category")
                    .Executes(_ => SetShowHiddenModules(true)))
                .Then(CommandNode.Literal("off")
                    .Describe("hide Hidden category")
                    .Executes(_ => SetShowHiddenModules(false))));
    }

    private static string SetShowHiddenModules(bool enabled)
    {
        ClientConfig.ShowHiddenModules = enabled;
        return $"showhiddenmodules -> {(enabled ? "on" : "off")}";
    }
}
