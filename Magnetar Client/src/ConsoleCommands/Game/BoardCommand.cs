using System;
using Magnetar_Client.Api;

namespace Magnetar_Client.ConsoleCommands;

/// <summary>
/// Modifies board sun or money values using ".board".
/// Format: .board sun/money set/add/remove {value}
/// </summary>
public sealed class BoardCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("board")
            .Describe("modify board sun or money")
            .Then(BuildResourceNode("sun"))
            .Then(BuildResourceNode("money"));
    }

    private static CommandNode BuildResourceNode(string resource)
    {
        return CommandNode.Literal(resource)
            .Describe(() => GetResourceDescription(resource))
            .Then(CommandNode.Literal("set")
                .Describe("set exact value")
                .Then(CommandNode.Arg<int>("value")
                    .Executes(ctx => Apply(resource, "set", ctx.Get<int>("value")))))
            .Then(CommandNode.Literal("add")
                .Describe("add to current value")
                .Then(CommandNode.Arg<int>("value", validator: RequireNonNegative)
                    .Executes(ctx => Apply(resource, "add", ctx.Get<int>("value")))))
            .Then(CommandNode.Literal("remove")
                .Describe("subtract from current value")
                .Then(CommandNode.Arg<int>("value", validator: RequireNonNegative)
                    .Executes(ctx => Apply(resource, "remove", ctx.Get<int>("value")))));
    }

    private static string RequireNonNegative(int value)
    {
        return value < 0 ? "value must be non-negative." : null;
    }

    private static string Apply(string resource, string action, int amount)
    {
        if (!GameData.PuBoardInstanceIsNull)
        {
            if (resource == "money")
                return "money is not available in Parallel Universe mode.";

            var puBoard = GameData.PuBoardInstance;
            int updatedSun = ComputeValue(puBoard.theSun, action, amount);
            puBoard.theSun = updatedSun;
            puBoard.RefreshSun();
            return $"board sun -> {updatedSun}";
        }

        if (GameData.BoardInstanceIsNull)
            return "no active board.";

        var board = GameData.BoardInstance;
        if (resource == "sun")
        {
            int updatedSun = ComputeValue(board.theSun, action, amount);
            board.theSun = updatedSun;
            return $"board sun -> {updatedSun}";
        }

        int updatedMoney = ComputeValue(board.theMoney, action, amount);
        board.theMoney = updatedMoney;
        return $"board money -> {updatedMoney}";
    }

    private static int ComputeValue(int current, string action, int amount)
    {
        long result = action switch
        {
            "set" => amount,
            "add" => (long)current + amount,
            "remove" => (long)current - amount,
            _ => current
        };

        if (result < 0L) return 0;
        if (result > int.MaxValue) return int.MaxValue;
        return (int)result;
    }

    private static string GetResourceDescription(string resource)
    {
        if (!GameData.PuBoardInstanceIsNull)
            return resource == "sun" ? $"current: {GameData.PuBoardInstance.theSun}" : "n/a in pu";

        if (GameData.BoardInstanceIsNull)
            return resource == "sun" ? "board sun" : "board money";

        return resource == "sun"
            ? $"current: {GameData.BoardInstance.theSun}"
            : $"current: {GameData.BoardInstance.theMoney}";
    }
}
