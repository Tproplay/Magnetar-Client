using System;
using System.Collections.Generic;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Represents a single autocomplete entry displayed above the console bar.
/// </summary>
public sealed class ConsoleSuggestion
{
    /// <summary>
    /// Full command text placed into the console input when accepted (including prefix).
    /// </summary>
    public string InsertText { get; init; }

    /// <summary>
    /// Primary label rendered on the left side of the suggestion row.
    /// </summary>
    public string DisplayText { get; init; }

    /// <summary>
    /// Optional dim usage or description rendered on the right side of the row.
    /// </summary>
    public string Description { get; init; }
}

/// <summary>
/// Parsed state passed to console commands and completion providers.
/// </summary>
public sealed class ConsoleCommandContext
{
    public char Prefix { get; init; }
    public string RawInput { get; init; }
    public string CommandName { get; init; }
    public string[] Args { get; init; }
    public bool HasTrailingSpace { get; init; }

    /// <summary>
    /// Index into <see cref="Args"/> that the user is currently typing when requesting completions,
    /// or <see cref="Args"/>.Length if <see cref="HasTrailingSpace"/> is true.
    /// </summary>
    public int ActiveArgIndex { get; init; }

    /// <summary>
    /// Text of the argument currently being typed (empty when <see cref="HasTrailingSpace"/> is true).
    /// </summary>
    public string CurrentArg { get; init; }
}

/// <summary>
/// Contract for commands registered under a console prefix (e.g. '/' or '.').
/// </summary>
public interface IConsoleCommand
{
    char Prefix { get; }
    string Name { get; }
    string[] Aliases { get; }
    string Description { get; }
    string Usage { get; }

    void Execute(ConsoleCommandContext context);
    IEnumerable<ConsoleSuggestion> GetCompletions(ConsoleCommandContext context);
}

/// <summary>
/// Optional dynamic handler for a registered prefix when no explicit <see cref="IConsoleCommand"/> matches.
/// Useful for data-driven namespaces such as '.' module commands.
/// </summary>
public sealed class ConsolePrefixHandler
{
    public char Prefix { get; init; }
    public string Name { get; init; }
    public Func<ConsoleCommandContext, bool> TryExecute { get; init; }
    public Func<ConsoleCommandContext, IEnumerable<ConsoleSuggestion>> GetFallbackSuggestions { get; init; }
}
