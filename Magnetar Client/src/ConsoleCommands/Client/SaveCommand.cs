using Magnetar_Client.Api;
using Magnetar_Client.Utils;

namespace Magnetar_Client.ConsoleCommands;

/// <summary>
/// Saves the current client configuration to disk immediately.
/// </summary>
public sealed class SaveCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("save")
            .Describe("Saves current config")
            .Executes(_ =>
            {
                SaveLoad.Save(true);
                return "Config saved.";
            });
    }
}
