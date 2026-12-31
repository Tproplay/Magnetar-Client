using System;
using System.Collections.Generic;
using System.Text;
using Magnetar_Client.Api;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Classifies entries emitted by <see cref="ConsoleCommandRegistry.OnCommandFeedback"/>.
/// </summary>
public enum ConsoleOutputKind
{
    Command,
    Output,
    Warning
}

/// <summary>
/// Manages per-prefix <see cref="CommandNode"/> trees, quoted-argument tokenization,
/// prefix-first/substring autocomplete matching, and typed command dispatch.
/// </summary>
public static class ConsoleCommandRegistry
{
    private sealed class PrefixBucket
    {
        public ConsolePrefixHandler Handler;
        public readonly CommandNode Root = CommandNode.Literal("root");
    }

    private static readonly Dictionary<char, PrefixBucket> _prefixes = new();
    private static bool _defaultsInitialized;

    /// <summary>
    /// When true, command feedback is not forwarded to the MelonLoader/BepInEx console logger.
    /// </summary>
    public static bool DisableExternalLog { get; set; }

    /// <summary>
    /// Raised whenever command execution produces a user-facing result or error message.
    /// </summary>
    public static event Action<string> OnCommandOutput;

    /// <summary>
    /// Raised for echoed commands, normal outputs, and warnings/errors in execution order.
    /// </summary>
    public static event Action<ConsoleOutputKind, string> OnCommandFeedback;

    public static void InitializeDefaults()
    {
        if (_defaultsInitialized) return;
        _defaultsInitialized = true;

        RegisterPrefix('/', "Client");
        RegisterPrefix('.', "Modules");
        RegisterPrefix('?', "Help");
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
            ConsoleLogger?.Error("Cannot register a null command.");
            return;
        }

        CommandNode rootNode = command.Build();
        rootNode?.SetOwnerCommandType(command.GetType());
        RegisterNode(command.Prefix, rootNode);
    }

    public static void RegisterNode(char prefix, CommandNode node)
    {
        if (node == null)
        {
            ConsoleLogger?.Error("Cannot register a null CommandNode.");
            return;
        }

        if (node.IsArg)
        {
            ConsoleLogger?.Error($"Root command node '{node.Name}' cannot be an argument node.");
            return;
        }

        if (string.IsNullOrWhiteSpace(node.Name))
        {
            ConsoleLogger?.Error("Cannot register a command with an empty name.");
            return;
        }

        if (!_prefixes.TryGetValue(prefix, out var bucket))
        {
            RegisterPrefix(prefix, prefix.ToString());
            bucket = _prefixes[prefix];
        }

        if (bucket.Root.TryGetLiteral(node.Name, out var existing) &&
            string.Equals(existing.Name, node.Name, StringComparison.OrdinalIgnoreCase))
        {
            ConsoleLogger?.Warning($"Command '{prefix}{node.Name}' is already registered. Overwriting.");
        }

        bucket.Root.Then(node);
    }

    public static bool UnregisterCommand(char prefix, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (!_prefixes.TryGetValue(prefix, out var bucket)) return false;
        return bucket.Root.RemoveLiteral(name);
    }

    public static ConsoleCommandContext ParseInput(string rawInput)
    {
        if (!StartsWithPrefix(rawInput)) return null;

        char prefix = rawInput[0];
        string body = rawInput.Substring(1);
        bool hasTrailingSpace = body.Length > 0 && char.IsWhiteSpace(body[body.Length - 1]);

        List<string> tokens = Tokenize(body);
        string[] args = tokens.Count > 0 ? tokens.ToArray() : Array.Empty<string>();
        int activeArgIndex = hasTrailingSpace ? args.Length : Math.Max(0, args.Length - 1);
        string currentArg = (!hasTrailingSpace && args.Length > 0) ? args[args.Length - 1] : "";
        int completedCount = hasTrailingSpace ? args.Length : Math.Max(0, args.Length - 1);

        return new ConsoleCommandContext
        {
            Prefix = prefix,
            RawInput = rawInput,
            CommandName = args.Length > 0 ? args[0] : "",
            BasePath = BuildBasePath(prefix, args, completedCount),
            Args = args,
            HasTrailingSpace = hasTrailingSpace,
            ActiveArgIndex = activeArgIndex,
            CurrentArg = currentArg
        };
    }

    public static List<ConsoleSuggestion> GetSuggestions(string rawInput, char extraPrefix = '\0', CommandNode extraRoot = null)
    {
        var results = new List<ConsoleSuggestion>();
        ConsoleCommandContext context = ParseInput(rawInput);
        if (context == null) return results;

        if (!_prefixes.TryGetValue(context.Prefix, out var bucket))
            return results;

        bool hasExtra = extraRoot != null && context.Prefix == extraPrefix;
        int completedCount = context.HasTrailingSpace
            ? context.Args.Length
            : Math.Max(0, context.Args.Length - 1);
        string currentWord = context.CurrentArg ?? "";

        // Walk the tree using completed tokens, capturing parsed argument values into context.
        CommandNode current = bucket.Root;
        var walkedChain = new List<CommandNode>(completedCount + 1);
        for (int i = 0; i < completedCount; i++)
        {
            CommandNode next = MatchChild(current, context.Args[i], context, out _);
            if (next == null && i == 0 && hasExtra)
            {
                next = MatchChild(extraRoot, context.Args[i], context, out _);
            }

            if (next == null)
            {
                if (current.TailSuggestionsProvider != null)
                {
                    string[] remaining = SliceArgs(context.Args, i, completedCount);
                    var tailSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var tailPrefix = new List<ConsoleSuggestion>();
                    var tailSub = new List<ConsoleSuggestion>();
                    AppendRankedSuggestions(current.TailSuggestionsProvider(context, remaining), currentWord, tailSeen, tailPrefix, tailSub);
                    results.AddRange(tailPrefix);
                    results.AddRange(tailSub);
                    return results;
                }

                if (bucket.Handler?.GetFallbackSuggestions != null)
                {
                    var fallbackSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var fallbackPrefix = new List<ConsoleSuggestion>();
                    var fallbackSub = new List<ConsoleSuggestion>();
                    AppendRankedSuggestions(bucket.Handler.GetFallbackSuggestions(context), currentWord, fallbackSeen, fallbackPrefix, fallbackSub);
                    results.AddRange(fallbackPrefix);
                    results.AddRange(fallbackSub);
                }
                return results;
            }

            if (!next.IsArg)
            {
                walkedChain.Add(next);
                if (!CommandFilterRegistry.IsVisible(walkedChain, context.Prefix))
                    return results;
            }
            current = next;
        }

        bool atRoot = ReferenceEquals(current, bucket.Root);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var literalPrefix = new List<ConsoleSuggestion>();
        var literalSub = new List<ConsoleSuggestion>();
        var dynamicPrefix = new List<ConsoleSuggestion>();
        var dynamicSub = new List<ConsoleSuggestion>();
        var placeholders = new List<ConsoleSuggestion>();

        // 1. Literal children (canonical names always; aliases only when typing a filter query).
        for (int i = 0; i < current.LiteralNodes.Count; i++)
        {
            CommandNode child = current.LiteralNodes[i];
            if (!IsChildVisible(walkedChain, child, context.Prefix)) continue;
            AddLiteralMatch(context, atRoot, child, child.Name, currentWord, seen, literalPrefix, literalSub);

            if (string.IsNullOrEmpty(currentWord) || child.Aliases == null) continue;
            for (int a = 0; a < child.Aliases.Length; a++)
            {
                AddLiteralMatch(context, atRoot, child, child.Aliases[a], currentWord, seen, literalPrefix, literalSub);
            }
        }

        // Scoped extra root literals (e.g. ".console clear" when inside the floating console window).
        if (atRoot && hasExtra)
        {
            for (int i = 0; i < extraRoot.LiteralNodes.Count; i++)
            {
                CommandNode child = extraRoot.LiteralNodes[i];
                if (!IsChildVisible(walkedChain, child, context.Prefix)) continue;
                AddLiteralMatch(context, true, child, child.Name, currentWord, seen, literalPrefix, literalSub);

                if (string.IsNullOrEmpty(currentWord) || child.Aliases == null) continue;
                for (int a = 0; a < child.Aliases.Length; a++)
                {
                    AddLiteralMatch(context, true, child, child.Aliases[a], currentWord, seen, literalPrefix, literalSub);
                }
            }
        }

        // 2. Argument children (dynamic suggestions if provided, otherwise non-insertable type placeholder).
        for (int i = 0; i < current.ArgNodes.Count; i++)
        {
            CommandNode argChild = current.ArgNodes[i];
            if (argChild.SuggestionsProvider != null)
            {
                AppendRankedSuggestions(argChild.SuggestionsProvider(context), currentWord, seen, dynamicPrefix, dynamicSub);
            }
            else
            {
                placeholders.Add(new ConsoleSuggestion
                {
                    InsertText = "",
                    DisplayText = argChild.FormatTypeHint(),
                    Description = argChild.GetDescription(),
                    IsInsertable = false
                });
            }
        }

        // 3. Extra suggestions attached directly to the current literal node.
        // Argument nodes own their SuggestionsProvider for completing the arg itself (step 2 above),
        // not for suggesting their children after the arg has already been entered.
        if (!current.IsArg && current.SuggestionsProvider != null)
        {
            AppendRankedSuggestions(current.SuggestionsProvider(context), currentWord, seen, dynamicPrefix, dynamicSub);
        }

        // 3b. Dynamic tail suggestions immediately after this node (e.g. ".m <module> ").
        if (current.TailSuggestionsProvider != null)
        {
            AppendRankedSuggestions(current.TailSuggestionsProvider(context, Array.Empty<string>()), currentWord, seen, dynamicPrefix, dynamicSub);
        }

        // 4. Optional prefix-level fallback suggestions at root.
        if (atRoot && bucket.Handler?.GetFallbackSuggestions != null)
        {
            AppendRankedSuggestions(bucket.Handler.GetFallbackSuggestions(context), currentWord, seen, dynamicPrefix, dynamicSub);
        }

        literalPrefix.Sort((a, b) => string.Compare(a.DisplayText, b.DisplayText, StringComparison.OrdinalIgnoreCase));
        literalSub.Sort((a, b) => string.Compare(a.DisplayText, b.DisplayText, StringComparison.OrdinalIgnoreCase));

        results.AddRange(literalPrefix);
        results.AddRange(dynamicPrefix);
        results.AddRange(literalSub);
        results.AddRange(dynamicSub);
        results.AddRange(placeholders);
        return results;
    }

    public static bool Execute(string rawInput, char extraPrefix = '\0', CommandNode extraRoot = null)
    {
        ConsoleCommandContext context = ParseInput(rawInput);
        if (context == null)
            return false;

        if (context.Args.Length == 0)
        {
            EmitWarning($"empty command for prefix '{context.Prefix}'.");
            return false;
        }

        if (!_prefixes.TryGetValue(context.Prefix, out var bucket))
        {
            EmitWarning($"unknown command prefix '{context.Prefix}'.");
            return false;
        }

        OnCommandFeedback?.Invoke(ConsoleOutputKind.Command, rawInput.Trim());

        bool hasExtra = extraRoot != null && context.Prefix == extraPrefix;

        try
        {
            CommandNode current = bucket.Root;
            var walkedChain = new List<CommandNode>(context.Args.Length);
            for (int i = 0; i < context.Args.Length; i++)
            {
                string token = context.Args[i];
                CommandNode next = MatchChild(current, token, context, out string error);
                if (next == null && i == 0 && hasExtra)
                {
                    next = MatchChild(extraRoot, token, context, out error);
                }

                if (next == null)
                {
                    if (current.TailHandler != null)
                    {
                        string[] remaining = SliceArgs(context.Args, i, context.Args.Length);
                        string tailResult = current.TailHandler(context, remaining);
                        if (!string.IsNullOrEmpty(tailResult))
                        {
                            EmitOutput(tailResult);
                        }
                        return true;
                    }

                    if (bucket.Handler?.TryExecute != null)
                    {
                        string fallbackMsg = bucket.Handler.TryExecute(context);
                        if (!string.IsNullOrEmpty(fallbackMsg))
                        {
                            EmitOutput(fallbackMsg);
                            return true;
                        }
                    }

                    if (!string.IsNullOrEmpty(error))
                    {
                        EmitWarning(error);
                    }
                    else if (i == 0)
                    {
                        EmitWarning($"unknown command: {context.Prefix}{token}");
                    }
                    else
                    {
                        string valid = current.FormatChildrenHint();
                        string msg = string.IsNullOrEmpty(valid)
                            ? $"unexpected argument: '{token}'"
                            : $"unknown argument '{token}'. expected: {valid}";
                        EmitWarning(msg);
                    }
                    return false;
                }

                if (!next.IsArg)
                {
                    walkedChain.Add(next);
                    if (!CommandFilterRegistry.IsAllowed(walkedChain, context.Prefix))
                    {
                        string blockedPath = BuildBasePath(context.Prefix, context.Args, i + 1);
                        EmitWarning($"command not available in current mode: {blockedPath}");
                        return false;
                    }
                }

                current = next;
            }

            if (current.Handler == null)
            {
                string valid = current.FormatChildrenHint();
                string path = BuildBasePath(context.Prefix, context.Args, context.Args.Length);
                string msg = string.IsNullOrEmpty(valid)
                    ? $"incomplete command: {path}"
                    : $"usage: {path} <{valid}>";
                EmitWarning(msg);
                return false;
            }

            string result = current.Handler(context);
            if (!string.IsNullOrEmpty(result))
            {
                EmitOutput(result);
            }
            return true;
        }
        catch (Exception ex)
        {
            if (!DisableExternalLog)
            {
                ConsoleLogger?.Error($"Error executing '{rawInput}': {ex}");
            }
            OnCommandOutput?.Invoke($"error: {ex.Message}");
            OnCommandFeedback?.Invoke(ConsoleOutputKind.Warning, $"error: {ex.Message}");
            return false;
        }
    }

    private static bool IsChildVisible(List<CommandNode> walkedChain, CommandNode child, char prefix)
    {
        walkedChain.Add(child);
        try
        {
            return CommandFilterRegistry.IsVisible(walkedChain, prefix);
        }
        finally
        {
            walkedChain.RemoveAt(walkedChain.Count - 1);
        }
    }

    private static CommandNode MatchChild(CommandNode node, string token, ConsoleCommandContext context, out string error)
    {
        error = null;

        // Always prefer exact literal match (case-insensitive, including aliases).
        if (node.TryGetLiteral(token, out CommandNode literal))
            return literal;

        // Otherwise evaluate argument children in registration order.
        for (int i = 0; i < node.ArgNodes.Count; i++)
        {
            CommandNode argNode = node.ArgNodes[i];
            if (argNode.TryParseArg(token, out object parsedValue, out string argError))
            {
                context.SetArg(argNode.Name, parsedValue);
                return argNode;
            }

            error ??= argError;
        }

        return null;
    }

    private static void AddLiteralMatch(
        ConsoleCommandContext context,
        bool atRoot,
        CommandNode child,
        string matchedToken,
        string query,
        HashSet<string> seen,
        List<ConsoleSuggestion> prefixMatches,
        List<ConsoleSuggestion> substringMatches)
    {
        string display = atRoot ? $"{context.Prefix}{matchedToken}" : matchedToken;
        string insert = atRoot
            ? $"{context.Prefix}{matchedToken}"
            : $"{context.BasePath} {matchedToken}";

        if (!seen.Add(insert)) return;

        string desc = child.GetDescription();
        if (string.IsNullOrEmpty(desc) && child.HasChildren)
        {
            desc = child.FormatChildrenHint();
        }

        var suggestion = new ConsoleSuggestion
        {
            InsertText = insert,
            DisplayText = display,
            Description = desc ?? "",
            IsInsertable = true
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
            if (item == null || string.IsNullOrEmpty(item.DisplayText) && string.IsNullOrEmpty(item.InsertText))
                continue;

            string key = item.IsInsertable ? item.InsertText : item.DisplayText;
            if (!seen.Add(key)) continue;

            string label = string.IsNullOrEmpty(item.DisplayText) ? item.InsertText : item.DisplayText;
            if (string.IsNullOrEmpty(query) ||
                label.StartsWith(query, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(item.InsertText) && item.InsertText.StartsWith(query, StringComparison.OrdinalIgnoreCase)))
            {
                prefixMatches.Add(item);
            }
            else if (label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     (!string.IsNullOrEmpty(item.InsertText) && item.InsertText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                substringMatches.Add(item);
            }
        }
    }

    private static string BuildBasePath(char prefix, string[] tokens, int count)
    {
        if (count <= 0) return "";

        var sb = new StringBuilder();
        sb.Append(prefix);
        for (int i = 0; i < count; i++)
        {
            if (i > 0) sb.Append(' ');
            string tok = tokens[i];
            if (tok.IndexOf(' ') >= 0)
            {
                sb.Append('"').Append(tok).Append('"');
            }
            else
            {
                sb.Append(tok);
            }
        }
        return sb.ToString();
    }

    internal static void EmitOutput(string message)
    {
        if (!DisableExternalLog)
        {
            ConsoleLogger?.Msg(message);
        }
        OnCommandOutput?.Invoke(message);
        OnCommandFeedback?.Invoke(ConsoleOutputKind.Output, message);
    }

    internal static void EmitWarning(string message)
    {
        if (!DisableExternalLog)
        {
            ConsoleLogger?.Warning(message);
        }
        OnCommandOutput?.Invoke(message);
        OnCommandFeedback?.Invoke(ConsoleOutputKind.Warning, message);
    }

    private static string[] SliceArgs(string[] args, int start, int end)
    {
        if (args == null || end <= start || start >= args.Length)
            return Array.Empty<string>();

        int clampedEnd = Math.Min(end, args.Length);
        int count = clampedEnd - start;
        if (count <= 0) return Array.Empty<string>();

        var result = new string[count];
        Array.Copy(args, start, result, 0, count);
        return result;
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
