using System;
using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands.Game;

public sealed partial class BoardCommand : IConsoleCommand
{
    public char Prefix => '/';

    public CommandNode Build()
    {
        var commandNode = CommandNode.Literal("board")
            .Describe("modify various board stats");
        BuildResource(commandNode);
        return commandNode;
    }
}
