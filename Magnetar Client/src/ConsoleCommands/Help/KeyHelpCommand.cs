using Magnetar_Client.Api;
using Magnetar_Client.Core.ConsoleManager_;

namespace Magnetar_Client.ConsoleCommands.Help;

/// <summary>
/// Captures the next key or key combination pressed and prints its Unity KeyCode name(s).
/// Format: ?key
/// </summary>
public sealed class KeyHelpCommand : IConsoleCommand
{
    public char Prefix => '?';

    public CommandNode Build()
    {
        return CommandNode.Literal("key")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("press a key or combo to print its KeyCode name")
            .Executes(_ =>
            {
                ConsoleKeyCapture.Start();
                return "press any key or key combo...";
            });
    }
}
