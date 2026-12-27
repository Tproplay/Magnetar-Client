using System;
using System.Collections.Generic;

namespace Magnetar_Client.Api;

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

    /// <summary>
    /// False for display-only placeholder hints (such as &lt;value: int&gt;) that should not overwrite input when accepted.
    /// </summary>
    public bool IsInsertable { get; init; } = true;
}

/// <summary>
/// Parsed execution and completion state passed to <see cref="CommandNode"/> handlers and suggestion providers.
/// </summary>
public sealed class ConsoleCommandContext
{
    private readonly Dictionary<string, object> _parsedArgs = new(StringComparer.OrdinalIgnoreCase);

    public char Prefix { get; init; }
    public string RawInput { get; init; }
    public string CommandName { get; init; }

    /// <summary>
    /// Completed prefix and tokens up to (not including) <see cref="CurrentArg"/>.
    /// Useful for suggestion providers building <see cref="ConsoleSuggestion.InsertText"/>.
    /// </summary>
    public string BasePath { get; init; }

    /// <summary>
    /// Raw tokens following the prefix.
    /// </summary>
    public string[] Args { get; init; } = Array.Empty<string>();

    public bool HasTrailingSpace { get; init; }

    /// <summary>
    /// Index of the token currently being typed when requesting completions.
    /// </summary>
    public int ActiveArgIndex { get; init; }

    /// <summary>
    /// Text of the argument currently being typed (empty when <see cref="HasTrailingSpace"/> is true).
    /// </summary>
    public string CurrentArg { get; init; }

    /// <summary>
    /// Returns the parsed argument value stored under <paramref name="name"/>, or <paramref name="defaultValue"/> if absent.
    /// </summary>
    public T Get<T>(string name, T defaultValue = default)
    {
        if (TryGet<T>(name, out T value))
            return value;

        return defaultValue;
    }

    /// <summary>
    /// Attempts to retrieve a parsed argument value stored under <paramref name="name"/>.
    /// </summary>
    public bool TryGet<T>(string name, out T value)
    {
        if (!string.IsNullOrEmpty(name) && _parsedArgs.TryGetValue(name, out object raw) && raw is T typed)
        {
            value = typed;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Checks whether a parsed argument value exists for <paramref name="name"/>.
    /// </summary>
    public bool Has(string name)
    {
        return !string.IsNullOrEmpty(name) && _parsedArgs.ContainsKey(name);
    }

    internal void SetArg(string name, object value)
    {
        if (!string.IsNullOrEmpty(name))
            _parsedArgs[name] = value;
    }
}

/// <summary>
/// Contract for tree-based commands registered under a console prefix (e.g. '/' or '.').
/// </summary>
public interface IConsoleCommand
{
    char Prefix { get; }
    CommandNode Build();
}

/// <summary>
/// Optional dynamic handler for a registered prefix when no <see cref="CommandNode"/> branch matches.
/// </summary>
public sealed class ConsolePrefixHandler
{
    public char Prefix { get; init; }
    public string Name { get; init; }
    public Func<ConsoleCommandContext, string> TryExecute { get; init; }
    public Func<ConsoleCommandContext, IEnumerable<ConsoleSuggestion>> GetFallbackSuggestions { get; init; }
}
