using System;
using System.Collections.Generic;
using Magnetar_Client.Core.ConsoleManager_;
using Magnetar_Client.Utils;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.ConsoleCommands;

/// <summary>
/// Saves the current client configuration to disk immediately.
/// </summary>
public sealed class SaveCommand : IConsoleCommand
{
    public char Prefix => '/';
    public string Name => "save";
    public string[] Aliases => Array.Empty<string>();
    public string Description => "Saves current config";
    public string Usage => "/save";

    public void Execute(ConsoleCommandContext context)
    {
        SaveLoad.Save(true);
        DebugLogger.Msg("[Console] Config saved.");
    }

    public IEnumerable<ConsoleSuggestion> GetCompletions(ConsoleCommandContext context)
    {
        return null;
    }
}
