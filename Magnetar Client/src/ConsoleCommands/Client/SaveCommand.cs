using Magnetar_Client.Api;
using Magnetar_Client.Utils;

namespace Magnetar_Client.ConsoleCommands.Client;

/// <summary>
/// Saves the current client configuration to disk immediately.
/// </summary>
public sealed class SaveCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("save")
            .Describe("Force saves current client config")
            .Executes(_ =>
            {
                SaveLoad.Save(true);
                return "Config saved.";
            });
    }
}
