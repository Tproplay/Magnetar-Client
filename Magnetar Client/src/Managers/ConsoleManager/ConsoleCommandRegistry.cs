using System;
using System.Collections.Generic;
using System.Text;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Manages console prefixes, command registration, quoted-argument parsing,
/// prefix-first/substring autocomplete matching, and command dispatch.
/// </summary>
public static class ConsoleCommandRegistry
{
    private sealed class PrefixBucket
    {
        public ConsolePrefixHandler Handler;
        public readonly List<IConsoleCommand> Commands = new();
        public readonly Dictionary<string, IConsoleCommand> Lookup = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Dictionary<char, PrefixBucket> _prefixes = new();
    private static bool _defaultsInitialized;

    public static void InitializeDefaults()
    {
        if (_defaultsInitialized) return;
        _defaultsInitialized = true;

        RegisterPrefix('/', "Client");
        RegisterPrefix('.', "Modules");
        // '?' is intentionally left unregistered for future use.
    }

    public static void RegisterPrefix(char prefix, string name, ConsolePrefixHandler handler = null)
    {
        if (!_prefixes.TryGetValue(prefix, out var bucket))
        {
            bucket = new PrefixBucket();
            _prefixes[prefix] = bucket;
        }

        bucket.Handler = handler ?? new ConsolePrefixHandler
        {
            Prefix = prefix,
            Name = name ?? prefix.ToString()
        };
    }

    public static bool IsPrefix(char c)
    {
        return _prefixes.ContainsKey(c);
    }

    public static bool StartsWithPrefix(string text)
    {
        return !string.IsNullOrEmpty(text) && _prefixes.ContainsKey(text[0]);
    }

    public static void RegisterCommand(IConsoleCommand command)
    {
        if (command == null)
        {
            DebugLogger.Error("[Console] Cannot register a null command.");
            return;
        }

        if (string.IsNullOrWhiteSpace(command.Name))
        {
            DebugLogger.Error("[Console] Cannot register a command with an empty name.");
            return;
        }

        if (!_prefixes.TryGetValue(command.Prefix, out var bucket))
        {
            RegisterPrefix(command.Prefix, command.Prefix.ToString());
            bucket = _prefixes[command.Prefix];
        }

        if (bucket.Lookup.ContainsKey(command.Name))
        {
            DebugLogger.Warning($"[Console] Command '{command.Prefix}{command.Name}' is already registered. Overwriting.");
            bucket.Commands.Remove(bucket.Lookup[command.Name]);
        }

        bucket.Commands.Add(command);
        bucket.Lookup[command.Name] = command;

        if (command.Aliases == null) return;
        for (int i = 0; i < command.Aliases.Length; i++)
        {
            string alias = command.Aliases[i];
            if (string.IsNullOrWhiteSpace(alias)) continue;
            bucket.Lookup[alias] = command;
        }
    }

    public static bool UnregisterCommand(char prefix, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (!_prefixes.TryGetValue(prefix, out var bucket)) return false;
        if (!bucket.Lookup.TryGetValue(name, out var cmd)) return false;

        bucket.Commands.Remove(cmd);
        bucket.Lookup.Remove(cmd.Name);

        if (cmd.Aliases != null)
        {
            for (int i = 0; i < cmd.Aliases.Length; i++)
            {
                string alias = cmd.Aliases[i];
                if (!string.IsNullOrWhiteSpace(alias) &&
                    bucket.Lookup.TryGetValue(alias, out var existing) &&
                    ReferenceEquals(existing, cmd))
                {
                    bucket.Lookup.Remove(alias);
                }
            }
        }

        return true;
    }

    public static ConsoleCommandContext ParseInput(string rawInput)
    {
        if (!StartsWithPrefix(rawInput)) return null;

        char prefix = rawInput[0];
        string body = rawInput.Substring(1);
        bool hasTrailingSpace = body.Length > 0 && char.IsWhiteSpace(body[body.Length - 1]);

        List<string> tokens = Tokenize(body);
        string commandName = tokens.Count > 0 ? tokens[0] : "";

        string[] args;
        if (tokens.Count > 1)
        {
            args = new string[tokens.Count - 1];
            tokens.CopyTo(1, args, 0, args.Length);
        }
        else
        {
            args = Array.Empty<string>();
        }

        int activeArgIndex = hasTrailingSpace ? args.Length : Math.Max(0, args.Length - 1);
        string currentArg = (!hasTrailingSpace && args.Length > 0) ? args[args.Length - 1] : "";

        return new ConsoleCommandContext
        {
            Prefix = prefix,
            RawInput = rawInput,
            CommandName = commandName,
            Args = args,
            HasTrailingSpace = hasTrailingSpace,
            ActiveArgIndex = activeArgIndex,
            CurrentArg = currentArg
        };
    }

    public static List<ConsoleSuggestion> GetSuggestions(string rawInput)
    {
        var results = new List<ConsoleSuggestion>();
        ConsoleCommandContext context = ParseInput(rawInput);
        if (context == null) return results;

        if (!_prefixes.TryGetValue(context.Prefix, out var bucket))
        {
            return results;
        }

        bool isTypingCommandName = !context.HasTrailingSpace && context.Args.Length == 0;

        if (isTypingCommandName)
        {
            string query = context.CommandName ?? "";
            var prefixMatches = new List<ConsoleSuggestion>();
            var substringMatches = new List<ConsoleSuggestion>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < bucket.Commands.Count; i++)
            {
                IConsoleCommand cmd = bucket.Commands[i];
                AddCommandMatch(context.Prefix, cmd, cmd.Name, query, seen, prefixMatches, substringMatches);

                if (cmd.Aliases == null) continue;
                for (int a = 0; a < cmd.Aliases.Length; a++)
                {
                    string alias = cmd.Aliases[a];
                    if (string.IsNullOrWhiteSpace(alias)) continue;
                    // Only surface alias matches when the user has typed something to narrow them down.
                    if (!string.IsNullOrEmpty(query))
                    {
                        AddCommandMatch(context.Prefix, cmd, alias, query, seen, prefixMatches, substringMatches);
                    }
                }
            }

            if (bucket.Handler?.GetFallbackSuggestions != null)
            {
                AppendRankedSuggestions(bucket.Handler.GetFallbackSuggestions(context), query, seen, prefixMatches, substringMatches);
            }

            prefixMatches.Sort((a, b) => string.Compare(a.DisplayText, b.DisplayText, StringComparison.OrdinalIgnoreCase));
            substringMatches.Sort((a, b) => string.Compare(a.DisplayText, b.DisplayText, StringComparison.OrdinalIgnoreCase));

            results.AddRange(prefixMatches);
            results.AddRange(substringMatches);
            return results;
        }

        // Typing arguments for a command
        if (bucket.Lookup.TryGetValue(context.CommandName, out var matchedCommand))
        {
            var completions = matchedCommand.GetCompletions(context);
            if (completions != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var prefixMatches = new List<ConsoleSuggestion>();
                var substringMatches = new List<ConsoleSuggestion>();
                AppendRankedSuggestions(completions, context.CurrentArg ?? "", seen, prefixMatches, substringMatches);

                results.AddRange(prefixMatches);
                results.AddRange(substringMatches);
            }
            return results;
        }

        if (bucket.Handler?.GetFallbackSuggestions != null)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var prefixMatches = new List<ConsoleSuggestion>();
            var substringMatches = new List<ConsoleSuggestion>();
            AppendRankedSuggestions(bucket.Handler.GetFallbackSuggestions(context), context.CurrentArg ?? "", seen, prefixMatches, substringMatches);

            results.AddRange(prefixMatches);
            results.AddRange(substringMatches);
        }

        return results;
    }

    public static bool Execute(string rawInput)
    {
        ConsoleCommandContext context = ParseInput(rawInput);
        if (context == null)
        {
            return false;
        }

        if (string.IsNullOrEmpty(context.CommandName))
        {
            DebugLogger.Warning($"[Console] Empty command for prefix '{context.Prefix}'.");
            return false;
        }

        if (!_prefixes.TryGetValue(context.Prefix, out var bucket))
        {
            DebugLogger.Warning($"[Console] Unknown command prefix '{context.Prefix}'.");
            return false;
        }

        try
        {
            if (bucket.Lookup.TryGetValue(context.CommandName, out var command))
            {
                command.Execute(context);
                return true;
            }

            if (bucket.Handler?.TryExecute != null && bucket.Handler.TryExecute(context))
            {
                return true;
            }

            DebugLogger.Warning($"[Console] Unknown command: {context.Prefix}{context.CommandName}");
            return false;
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[Console] Error executing '{rawInput}': {ex}");
            return false;
        }
    }

    private static void AddCommandMatch(
        char prefix,
        IConsoleCommand cmd,
        string matchedToken,
        string query,
        HashSet<string> seen,
        List<ConsoleSuggestion> prefixMatches,
        List<ConsoleSuggestion> substringMatches)
    {
        string insert = $"{prefix}{matchedToken}";
        if (!seen.Add(insert)) return;

        string hint = !string.IsNullOrEmpty(cmd.Usage) ? cmd.Usage : cmd.Description;
        var suggestion = new ConsoleSuggestion
        {
            InsertText = insert,
            DisplayText = insert,
            Description = hint ?? ""
        };

        if (string.IsNullOrEmpty(query) || matchedToken.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            prefixMatches.Add(suggestion);
        }
        else if (matchedToken.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            substringMatches.Add(suggestion);
        }
    }

    private static void AppendRankedSuggestions(
        IEnumerable<ConsoleSuggestion> source,
        string query,
        HashSet<string> seen,
        List<ConsoleSuggestion> prefixMatches,
        List<ConsoleSuggestion> substringMatches)
    {
        if (source == null) return;

        foreach (var item in source)
        {
            if (item == null || string.IsNullOrEmpty(item.InsertText)) continue;
            if (!seen.Add(item.InsertText)) continue;

            string label = string.IsNullOrEmpty(item.DisplayText) ? item.InsertText : item.DisplayText;
            if (string.IsNullOrEmpty(query) || label.StartsWith(query, StringComparison.OrdinalIgnoreCase) || item.InsertText.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            {
                prefixMatches.Add(item);
            }
            else if (label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || item.InsertText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                substringMatches.Add(item);
            }
        }
    }

    private static List<string> Tokenize(string input)
    {
        var tokens = new List<string>();
        if (string.IsNullOrEmpty(input)) return tokens;

        var current = new StringBuilder();
        bool inQuotes = false;
        bool escaped = false;
        bool hasToken = false;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];

            if (escaped)
            {
                current.Append(c);
                escaped = false;
                hasToken = true;
                continue;
            }

            if (c == '\\')
            {
                escaped = true;
                hasToken = true;
                continue;
            }

            if (c == '"')
            {
                inQuotes = !inQuotes;
                hasToken = true;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (hasToken)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }
                continue;
            }

            current.Append(c);
            hasToken = true;
        }

        if (escaped)
        {
            current.Append('\\');
        }

        if (hasToken)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }
}
