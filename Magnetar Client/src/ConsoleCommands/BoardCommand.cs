using System;
using System.Collections.Generic;
using System.Globalization;
using Magnetar_Client.Core.ConsoleManager_;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.ConsoleCommands;

/// <summary>
/// Modifies board sun or money values using ".board".
/// Format: .board sun/money set/add/remove {value}
/// </summary>
public sealed class BoardCommand : IConsoleCommand
{
    public char Prefix => '.';
    public string Name => "board";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "modify board sun or money";
    public string Usage => ".board sun/money set/add/remove {value}";

    private static readonly (string Name, string Description)[] Resources =
    {
        ("sun", "board sun"),
        ("money", "board money")
    };

    private static readonly (string Action, string Description)[] Actions =
    {
        ("set", "set exact value"),
        ("add", "add to current value"),
        ("remove", "subtract from current value")
    };

    public void Execute(ConsoleCommandContext context)
    {
        if (context.Args.Length < 3)
        {
            DebugLogger.Warning($"[Console] usage: {Usage}");
            return;
        }

        string resource = context.Args[0].Trim().ToLowerInvariant();
        string action = context.Args[1].Trim().ToLowerInvariant();
        string valueArg = context.Args[2].Trim();

        if (resource != "sun" && resource != "money")
        {
            DebugLogger.Warning($"[Console] invalid resource '{resource}'. usage: {Usage}");
            return;
        }

        if (action != "set" && action != "add" && action != "remove")
        {
            DebugLogger.Warning($"[Console] invalid action '{action}'. usage: {Usage}");
            return;
        }

        if (!int.TryParse(valueArg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int amount))
        {
            DebugLogger.Warning($"[Console] invalid integer value '{valueArg}'. usage: {Usage}");
            return;
        }

        if ((action == "add" || action == "remove") && amount < 0)
        {
            DebugLogger.Warning($"[Console] value must be non-negative for '{action}'. usage: {Usage}");
            return;
        }

        if (!GameData.PuBoardInstanceIsNull)
        {
            if (resource == "money")
            {
                DebugLogger.Warning("[Console] money is not available in Parallel Universe mode.");
                return;
            }

            PuBoard puBoard = GameData.PuBoardInstance;
            int updatedSun = ComputeValue(puBoard.theSun, action, amount);
            puBoard.theSun = updatedSun;
            puBoard.RefreshSun();
            DebugLogger.Msg($"[Console] board sun -> {updatedSun}");
            return;
        }

        if (GameData.BoardInstanceIsNull)
        {
            DebugLogger.Warning("[Console] no active board.");
            return;
        }

        var board = GameData.BoardInstance;
        if (resource == "sun")
        {
            int updatedSun = ComputeValue(board.theSun, action, amount);
            board.theSun = updatedSun;
            DebugLogger.Msg($"[Console] board sun -> {updatedSun}");
        }
        else
        {
            int updatedMoney = ComputeValue(board.theMoney, action, amount);
            board.theMoney = updatedMoney;
            DebugLogger.Msg($"[Console] board money -> {updatedMoney}");
        }
    }

    public IEnumerable<ConsoleSuggestion> GetCompletions(ConsoleCommandContext context)
    {
        string cmd = $"{context.Prefix}{context.CommandName.ToLowerInvariant()}";

        if (context.ActiveArgIndex == 0)
        {
            for (int i = 0; i < Resources.Length; i++)
            {
                string name = Resources[i].Name;
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{cmd} {name}",
                    DisplayText = name,
                    Description = GetResourceDescription(name)
                };
            }
            yield break;
        }

        if (context.ActiveArgIndex == 1 && context.Args.Length >= 1)
        {
            string resourceArg = context.Args[0].Trim().ToLowerInvariant();
            if (resourceArg != "sun" && resourceArg != "money") yield break;

            for (int i = 0; i < Actions.Length; i++)
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{cmd} {resourceArg} {Actions[i].Action}",
                    DisplayText = Actions[i].Action,
                    Description = Actions[i].Description
                };
            }
        }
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
        {
            return resource == "sun" ? $"current: {GameData.PuBoardInstance.theSun}" : "n/a in pu";
        }

        if (GameData.BoardInstanceIsNull)
        {
            return resource == "sun" ? "board sun" : "board money";
        }

        return resource == "sun"
            ? $"current: {GameData.BoardInstance.theSun}"
            : $"current: {GameData.BoardInstance.theMoney}";
    }
}
